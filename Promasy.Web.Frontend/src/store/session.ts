import { acceptHMRUpdate, defineStore } from "pinia";
import { jwtDecode } from "jwt-decode";
import { en } from "@/i18n/settings/en";
import AuthApi from "@/services/api/auth";
import LocalStore, { keys } from "@/services/local-store";
import { isTokenExpired } from "@/utils/token-utils";
import {PermissionCondition} from "@/constants/PermissionConditionEnum";
import {PermissionAction} from "@/constants/PermissionActionEnum";

let activeRefresh: Promise<boolean> | undefined;

function withRefreshLock<T>(action: () => Promise<T>): Promise<T> {
  // Web Locks are available only in secure contexts
  return "locks" in navigator
    ? navigator.locks.request("promasy-token-refresh", action) as Promise<T>
    : action();
}

export const useSessionStore = defineStore("session", {
  state: (): Session => ({
    locale: LocalStore.get(keys.language) ?? en.key,
    user: undefined,
    permissions: {},
    lastUrl: undefined,
    year: new Date().getFullYear(),
    darkMode: LocalStore.get(keys.darkMode) === "true",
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
      const response = await AuthApi.authUser({
        user: username,
        password: password,
      });
      if (!response.success) {
        throw response.error;
      }
      rememberMe ? LocalStore.allow() : LocalStore.disable();

      if (response.data?.token) {
        this.loginWithToken(response.data.token);
        await this.loadPermissionsAsync();
      }
    },
    /**
     * Replaces the access token. A refresh token can be used only once and its reuse revokes the session,
     * so concurrent callers share one refresh.
     * @param rejectedToken token which was not accepted by the server, the current one by default
     * @returns false when the session is over
     */
    async refreshTokenAsync(rejectedToken?: string): Promise<boolean> {
      rejectedToken ??= this.user?.token;
      if (this.user && this.user.token !== rejectedToken) {
        return true;
      }
      activeRefresh ??= this.replaceTokenAsync(rejectedToken).finally(() => { activeRefresh = undefined; });
      return activeRefresh;
    },
    async replaceTokenAsync(rejectedToken: string | undefined): Promise<boolean> {
      const token = await withRefreshLock(async () => {
        // another tab could have refreshed the token while this one was waiting
        const storedToken = LocalStore.get(keys.token);
        if (storedToken && storedToken !== rejectedToken && !isTokenExpired(storedToken)) {
          return storedToken;
        }
        const response = await AuthApi.refreshToken();
        const newToken = response.success ? response.data!.token : undefined;
        if (newToken) {
          // store the token before the next tab gets the lock
          LocalStore.set(keys.token, newToken);
        }
        return newToken;
      });
      if (!token) {
        await this.logoutAsync();
        return false;
      }
      this.loginWithToken(token);
      await this.loadPermissionsAsync();
      return true;
    },
    loginWithToken(token: string) {
      const decodedToken = jwtDecode<Record<string, string>>(token);
      this.user = {
        token: token,
        roles: decodedToken[claims.roles].split(",").map(r => parseInt(r)),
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
    async logoutAsync() {
      LocalStore.remove(keys.token);
      // a refresh which is still running would leave a new token active
      await withRefreshLock(async () => {
        try {
          await AuthApi.revokeToken();
        } finally {
          // the refresh could have stored a new token in the meantime
          LocalStore.remove(keys.token);
        }
      });
      this.user = undefined;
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
  subDepartmentId: 'subDepartmentId',
  roles: 'role'
}
