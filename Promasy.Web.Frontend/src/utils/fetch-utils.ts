import { getCultureName, i18n } from "@/i18n";
import { useSessionStore, SessionUser } from "@/store/session";
import { Router } from "@/router";

export const Fetch = {
  Get: function <TOkResponse, TErrorResponse>(
    input: RequestInfo | URL,
    init?: RequestInit | undefined,
  ): Promise<Response<TOkResponse, TErrorResponse>> {
    return typedFetchAsync<TOkResponse, TErrorResponse>("GET", input, init, true);
  },
  GetFile: function <TErrorResponse>(
    input: RequestInfo | URL,
    init?: RequestInit | undefined,
  ): Promise<Response<Blob, TErrorResponse>> {
    return typedFetchAsync<Blob, TErrorResponse>("GET", input, init, true, r => r.blob());
  },
  Post: function <TOkResponse, TErrorResponse>(
    input: RequestInfo | URL,
    init?: RequestInit | undefined,
  ): Promise<Response<TOkResponse, TErrorResponse>> {
    return typedFetchAsync<TOkResponse, TErrorResponse>("POST", input, init, true);
  },
  Put: function <TOkResponse, TErrorResponse>(
    input: RequestInfo | URL,
    init?: RequestInit | undefined,
  ): Promise<Response<TOkResponse, TErrorResponse>> {
    return typedFetchAsync<TOkResponse, TErrorResponse>("PUT", input, init, true);
  },
  Delete: function <TOkResponse, TErrorResponse>(
    input: RequestInfo | URL,
    init?: RequestInit | undefined,
  ): Promise<Response<TOkResponse, TErrorResponse>> {
    return typedFetchAsync<TOkResponse, TErrorResponse>("DELETE", input, init, true);
  },
};

// the session store handles their failures
const sessionUrls = [ "/api/auth/refresh", "/api/auth/revoke", "/api/auth/permissions" ];

async function typedFetchAsync<TOkResponse, TErrorResponse>(
  method: string,
  input: RequestInfo | URL,
  init?: RequestInit,
  retry?: boolean,
  readBodyAsync: (response: globalThis.Response) => Promise<unknown> = safeReadJsonBodyAsync,
): Promise<Response<TOkResponse, TErrorResponse>> {
  // init is reused by the retry, so it must stay unchanged
  const ri: RequestInit = { ...init, method };

  const { user, refreshTokenAsync } = useSessionStore();
  ri.headers = buildHeaders(ri, user);

  const fetchResponse = await fetch(input, ri);
  const response: Response<TOkResponse, TErrorResponse> = {
    success: fetchResponse.ok,
    status: fetchResponse.status,
    statusText: fetchResponse.statusText,
  };

  if (fetchResponse.ok) {
    response.data = await readBodyAsync(fetchResponse) as TOkResponse;
  } else if (fetchResponse.status === 401) {
    if (sessionUrls.some(u => u === input)) {
      return response;
    }
    if (retry && user && await refreshTokenAsync(user.token)) {
      return typedFetchAsync<TOkResponse, TErrorResponse>(method, input, init, false, readBodyAsync);
    }
    if (!useSessionStore().user) {
      await Router.push({ name: "Login" });
    } else if (!retry) {
      // the server does not accept a token which it has just issued
      await Router.push({ name: "Logout" });
    } else {
      // the session is kept, but the token could not be refreshed now
      response.error = { detail: i18n.global.t("sessionNotRefreshed") } as TErrorResponse;
    }
  } else {
    response.error = await safeReadJsonBodyAsync(fetchResponse) as TErrorResponse;
  }
  return response;
}

function buildHeaders(ri: RequestInit, user: SessionUser | undefined): Headers {
  const headers = new Headers(ri.headers);
  const { locale } = useSessionStore();
  headers.append("Accept-Language", getCultureName(locale));
  headers.append("Time-Zone", Intl.DateTimeFormat().resolvedOptions().timeZone);

  const token = user?.token;
  if (token) {
    headers.append("Authorization", `Bearer ${ token }`);
  }
  const contentNotDefined = !headers.has("Content-Type");
  if (contentNotDefined && ri.body) {
    headers.append("Content-Type", "application/json");
  }
  return headers;
}

async function safeReadJsonBodyAsync(response: globalThis.Response) {
  try {
    return await response.json();
  } catch {
    return undefined;
  }
}

export interface Response<TOkResponse, TErrorResponse> {
  success: boolean;
  status: number;
  statusText: string;
  data?: TOkResponse;
  error?: TErrorResponse;
}

export interface ErrorApiResponse extends Error {
  type: string,
  title: string,
  status: number,
  detail: string,
  errors?: Record<string, string[]>;
}

export interface PagedResponse<T> {
  page: number;
  total: number;
  collection: T[];
}

export interface SelectItem<T> {
  value: T;
  text: string;
}