// Prevents an open redirect.
export function safeReturnUrl(url: string | null): string {
  return url?.startsWith('/') && !url.startsWith('//') ? url : '/';
}
