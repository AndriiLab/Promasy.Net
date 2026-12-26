import { ErrorApiResponse, Response, Fetch } from "@/utils/fetch-utils";
import {PermissionAction} from "@/constants/PermissionActionEnum";
import {PermissionCondition} from "@/constants/PermissionConditionEnum";

// a stalled request must not keep the other tabs waiting for the session lock
const timeoutMs = 15_000;
// longer, because the server replaces the token even if nobody waits for it, and then the old one counts as reused
const refreshTimeoutMs = 30_000;

export default {
  authUser(userData: AuthUserRequest): Promise<Response<AuthUserResponse, ErrorApiResponse>> {
    return Fetch.Post<AuthUserResponse, ErrorApiResponse>("/api/auth", { body: JSON.stringify(userData), signal: AbortSignal.timeout(timeoutMs) });
  },
  refreshToken(): Promise<Response<AuthUserResponse, ErrorApiResponse>> {
    return Fetch.Get<AuthUserResponse, ErrorApiResponse>("/api/auth/refresh", { signal: AbortSignal.timeout(refreshTimeoutMs) });
  },
  revokeToken(): Promise<Response<string, ErrorApiResponse>> {
    return Fetch.Post<string, ErrorApiResponse>("/api/auth/revoke", { signal: AbortSignal.timeout(timeoutMs) });
  },
  getPermissions(): Promise<Response<PermissionsResponse, ErrorApiResponse>> {
    return Fetch.Get<PermissionsResponse, ErrorApiResponse>("/api/auth/permissions");
  },
};

interface AuthUserRequest {
  user: string;
  password: string;
}

interface AuthUserResponse {
  token: string;
}

interface PermissionsResponse {
  permissions: EndpointPermission[];
}

export interface EndpointPermission {
  tag: string;
  action: PermissionAction,
  condition: PermissionCondition;
}
