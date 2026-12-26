import { acceptHMRUpdate, defineStore } from "pinia";
import { jwtDecode } from "jwt-decode";
import { en } from "@/i18n/settings/en";
import AuthApi from "@/services/api/auth";
import LocalStore, { keys } from "@/services/local-store";
import { isTokenExpired } from "@/utils/token-utils";
import {PermissionCondition} from "@/constants/PermissionConditionEnum";
import {PermissionAction} from "@/constants/PermissionActionEnum";

let activeRefresh: Promise<boolean> | undefined;
let activeLogout: Promise<void> | undefined;
// changes when a session starts or ends, so an operation of an old session does not affect a newer one
let sessionNumber = 0;
let loginNumber = 0;

// Web Locks are available only in secure contexts
const hasWebLocks = "locks" in navigator;
const maxLogoutWaitMs = 5_000;

/**
 * Login, refresh and logout replace the same refresh token cookie, so only one of them runs at a time in all tabs.
 * @param maxWaitMs the action runs without the lock when another tab does not release it in this time
 */
async function withSessionLock<T>(action: () => Promise<T>, maxWaitMs?: number): Promise<T> {
  if (!hasWebLocks) {
    return action();
  }
  let isStarted = false;
  try {
    return await navigator.locks.request(
      "promasy-token-refresh",
      { signal: maxWaitMs ? AbortSignal.timeout(maxWaitMs) : undefined },
      () => {
        isStarted = true;
        return action();
      }) as T;
  } catch (err) {
    if (isStarted) {
      throw err;
    }
    return action();
  }
}

/**
 * Revokes the session, with one more try when it fails
 * @returns false when the server did not confirm it
 */
async function revokeTokenAsync(): Promise<boolean> {
  for (let i = 0; i < 2; i++) {
    const response = await AuthApi.revokeToken().catch(() => undefined);
    if (response?.success) {
      return true;
    }
  }
  return false;
}

/**
 * Returns a token which another tab has stored instead of the rejected one
 */
function getTokenOfAnotherTab(rejectedToken: string | undefined): string | undefined {
  const token = LocalStore.get(keys.token);
  return token && token !== rejectedToken && !isTokenExpired(token) ? token : undefined;
}

export const useSessionStore = defineStore("session", {
  state: (): Session => ({
    locale: LocalStore.get(keys.language) ?? en.key,
    user: undefined,
    permissions: {},
    lastUrl: undefined,
    year: new Date().getFullYear(),
    darkMode: LocalStore.get(keys.darkMode) === "true",
    isRevokeFailed: false,
  }),
  actions: {
    setLanguage(language: string) {
      this.locale = language;
      LocalStore.set(keys.language, this.locale);
    },
    setDarkMode(darkMode: boolean) {
      this.darkMode = darkMode;
      LocalStore.set(keys.darkMode, darkMode.toString());
    },
    setYear(year: number) {
      this.year = year;
    },
    async loginAsync(username: string, password: string, rememberMe: boolean) {
      const response = await withSessionLock(async () => {
        const response = await AuthApi.authUser({
          user: username,
          password: password,
        });
        if (response.success) {
          rememberMe ? LocalStore.allow() : LocalStore.disable();
        }
        if (response.data?.token) {
          sessionNumber++;
          loginNumber++;
          this.isRevokeFailed = false;
          this.loginWithToken(response.data.token);
        }
        return response;
        // no time limit: a late response of a refresh in another tab would replace the cookie of the new session
      });
      if (!response.success) {
        throw response.error;
      }
      if (response.data?.token) {
        await this.loadPermissionsAsync();
      }
    },
    /**
     * Replaces the access token. A refresh token can be used only once and its reuse revokes the session,
     * so concurrent callers share one refresh.
     * @param rejectedToken token which was not accepted by the server, the current one by default
     * @returns false when there is no new token. The session is over only if the server has refused to refresh it,
     * then there is no user anymore.
     */
    async refreshTokenAsync(rejectedToken?: string): Promise<boolean> {
      rejectedToken ??= this.user?.token;
      if (!this.user) {
        return false;
      }
      if (this.user.token !== rejectedToken) {
        return true;
      }
      activeRefresh ??= this.replaceTokenAsync(rejectedToken).finally(() => { activeRefresh = undefined; });
      return activeRefresh;
    },
    async replaceTokenAsync(rejectedToken: string | undefined): Promise<boolean> {
      const session = sessionNumber;
      const { token, isOver } = await withSessionLock(async (): Promise<{ token?: string, isOver?: boolean }> => {
        // another tab could have refreshed the token while this one was waiting
        const token = getTokenOfAnotherTab(rejectedToken);
        if (token) {
          return { token };
        }
        const wasStored = !!LocalStore.get(keys.token);
        // no answer from the server is handled as its failure
        const response = await AuthApi.refreshToken().catch(() => undefined);
        if (session !== sessionNumber) {
          return {};
        }
        if (!response?.success) {
          // without the lock another tab could have been faster
          return { token: getTokenOfAnotherTab(rejectedToken), isOver: response?.status === 401 };
        }
        if (hasWebLocks && wasStored && !LocalStore.get(keys.token)) {
          // The user has signed out in the meantime, do not bring the session back. The token is revoked here too,
          // the tab which waits for the lock to do it can be closed already.
          const isRevoked = await revokeTokenAsync();
          // a logout in this tab is next and tries it again
          this.isRevokeFailed = !isRevoked && !activeLogout;
          return { isOver: true };
        }
        const newToken = response.data!.token;
        // store the token before the next tab gets the lock
        LocalStore.set(keys.token, newToken);
        return { token: newToken };
      });
      if (session !== sessionNumber) {
        return false;
      }
      if (token) {
        this.loginWithToken(token);
        await this.loadPermissionsAsync();
        return true;
      }
      if (isOver) {
        // the refresh token is refused or revoked, so there is nothing to revoke
        if (LocalStore.get(keys.token) === rejectedToken) {
          LocalStore.remove(keys.token);
        }
        this.endSession();
      }
      return false;
    },
    loginWithToken(token: string) {
      const decodedToken = jwtDecode<Record<string, string> & { role?: string | string[] }>(token);
      this.user = {
        token: token,
        roles: parseRoles(decodedToken.role),
        id: parseInt(decodedToken[claims.id]),
        firstName: decodedToken[claims.firstName],
        middleName: decodedToken[claims.middleName],
        lastName: decodedToken[claims.lastName],
        email: decodedToken[claims.email],
        organization: decodedToken[claims.organization],
        department: decodedToken[claims.department],
        subDepartment: decodedToken[claims.subDepartment],
        organizationId: parseInt(decodedToken[claims.organizationId]),
        departmentId: parseInt(decodedToken[claims.departmentId]),
        subDepartmentId: parseInt(decodedToken[claims.subDepartmentId]),
      };

      LocalStore.set(keys.token, token);
      LocalStore.set(keys.language, this.locale);
    },
    endSession() {
      sessionNumber++;
      this.user = undefined;
    },
    /**
     * Ends the session on the server too. Only for a logout by the user.
     */
    async logoutAsync(): Promise<void> {
      activeLogout ??= this.revokeSessionAsync().finally(() => { activeLogout = undefined; });
      return activeLogout;
    },
    async revokeSessionAsync(): Promise<void> {
      // Only a newer login makes the logout unnecessary. A refresh can also end the session while this one waits.
      const login = loginNumber;
      LocalStore.remove(keys.token);
      // a refresh which is still running would leave a new token active
      await withSessionLock(async () => {
        if (login !== loginNumber) {
          return;
        }
        const isRevoked = await revokeTokenAsync();
        if (login === loginNumber) {
          // the refresh could have stored a new token in the meantime
          LocalStore.remove(keys.token);
          this.endSession();
          this.isRevokeFailed = !isRevoked;
        }
      }, maxLogoutWaitMs);
    },
    async loadPermissionsAsync() {
      const response = await AuthApi.getPermissions();
      if (!response.success) {
        return;
      }
      this.permissions = {};
      for (const permission of response.data!.permissions) {
        if(!(permission.tag in this.permissions)) {
          this.permissions[permission.tag] = {};
        }

        this.permissions[permission.tag][permission.action] = permission.condition;
      }
    }
  },
  getters: {
    getLastUrl(): string {
      return getUrl(this.lastUrl);
    },
    isUserAdmin(): boolean {
      return this.user?.roles.some(r => r === 1) ?? false;
    }
  },
});

/**
 * The claim is a string for one role, an array for several and is missing without roles
 */
function parseRoles(claim: string | string[] | undefined): number[] {
  return [claim ?? []].flat().map(r => parseInt(r));
}

function getUrl(url: string | undefined) {
  return url ?? "/";
}

// Add HMR support
if (import.meta.hot) {
  import.meta.hot.accept(acceptHMRUpdate(useSessionStore, import.meta.hot));
}

export interface Session {
  locale: string;
  user?: SessionUser;
  permissions: Record<string, Partial<Record<PermissionAction, PermissionCondition>>>;
  lastUrl?: string;
  year: number;
  darkMode: boolean;
  /** the session is over in this browser, but can still be active on the server */
  isRevokeFailed: boolean;
}

export interface SessionUser {
  id: number;
  firstName: string;
  middleName: string;
  lastName: string;
  email: string;

  roles: number[];

  organization: string;
  organizationId: number;
  department: string;
  departmentId: number;
  subDepartment: string;
  subDepartmentId: number;
  token: string;
}
const claims = {
  id: 'unique_name',
  firstName: 'given_name',
  middleName: 'middleName',
  lastName: 'family_name',
  email: 'email',
  organization: 'organization',
  department: 'department',
  subDepartment: 'subDepartment',
  organizationId: 'organizationId',
  departmentId: 'departmentId',
  subDepartmentId: 'subDepartmentId'
}
