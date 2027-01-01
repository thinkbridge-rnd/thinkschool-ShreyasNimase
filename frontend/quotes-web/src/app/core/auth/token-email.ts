// For display only: the signature is not checked here, the API does that.
function claimFromToken(token: string, name: 'email' | 'sub'): string {
  try {
    const base64 = (token.split('.')[1] ?? '').replace(/-/g, '+').replace(/_/g, '/');
    const bytes = Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
    const claims: unknown = JSON.parse(new TextDecoder().decode(bytes));
    const value = (claims as Record<string, unknown> | null)?.[name];
    return typeof value === 'string' ? value : '';
  } catch {
    return '';
  }
}

export const emailFromToken = (token: string): string => claimFromToken(token, 'email');

export const userIdFromToken = (token: string): string => claimFromToken(token, 'sub');
