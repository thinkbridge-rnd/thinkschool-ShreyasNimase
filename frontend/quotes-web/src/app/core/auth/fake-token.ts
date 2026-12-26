// Test helper: an unsigned token shaped like the API's, carrying only the email.
export function fakeToken(email: string): string {
  const bytes = new TextEncoder().encode(JSON.stringify({ email }));
  const payload = btoa(String.fromCharCode(...bytes))
    .replace(/\+/g, '-')
    .replace(/\//g, '_')
    .replace(/=+$/, '');
  return `header.${payload}.signature`;
}
