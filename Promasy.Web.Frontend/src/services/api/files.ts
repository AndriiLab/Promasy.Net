import { ErrorApiResponse, Fetch, Response } from "@/utils/fetch-utils";

const urlLifetimeMs = 60_000;

export default {
  async openAsync(fileKey: string): Promise<Response<Blob, ErrorApiResponse>> {
    const response = await Fetch.GetFile<ErrorApiResponse>(`/api/files/${ fileKey }`);
    if (response.success) {
      openBlob(response.data!, fileKey);
    }
    return response;
  },
};

function openBlob(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob);
  if (!window.open(url, "_blank")) {
    // the browser blocked the new tab
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    link.click();
  }
  setTimeout(() => URL.revokeObjectURL(url), urlLifetimeMs);
}
