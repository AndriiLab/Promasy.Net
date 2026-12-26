import { Router } from "@/router";
import { useSessionStore } from "@/store/session";
import { ErrorApiResponse, Response } from "@/utils/fetch-utils";

export type FailedResponse = Pick<Response<unknown, ErrorApiResponse>, "status" | "error">;

/**
 * Opens the error page for a page which could not be loaded.
 * @param response failed response, undefined when the address itself is wrong
 */
export default async function openErrorPageAsync(response: FailedResponse | undefined) {
  if (!useSessionStore().user) {
    // the session is over and Login is already open
    return;
  }
  switch (response?.status) {
    case undefined:
    case 404:
      await Router.push({ name: "NotFound" });
      break;
    case 403:
      await Router.push({ name: "AccessDenied" });
      break;
    default:
      await Router.push({ name: "Error", state: { detail: response?.error?.detail } });
  }
}
