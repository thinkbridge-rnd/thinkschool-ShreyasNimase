// Test helper: an unsigned token shaped like the API's, carrying only the email and user id.
export function fakeToken(email: string, sub = 'user-1'): string {
  const bytes = new TextEncoder().encode(JSON.stringify({ email, sub }));
  const payload = btoa(String.fromCharCode(...bytes))
    .replace(/\+/g, '-')
    .replace(/\//g, '_')
    .replace(/=+$/, '');
  return `header.${payload}.signature`;
}
