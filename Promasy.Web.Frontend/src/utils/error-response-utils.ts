import { ErrorApiResponse } from "@/utils/fetch-utils";

export default function processError(error: ErrorApiResponse | undefined, callback: (errs: Record<string, string[]>) => void) {
  if (!error) {
    return;
  }
  let errs = error.errors;
  if (!errs) {
    errs = {} as Record<string, string[]>;
    errs[""] = [ error.detail ];
  }
  callback(errs);
}