# 0002: Our own JWTs plus Microsoft Entra as a second token issuer

**Status:** Accepted

## Context
The API needs logins for its own users (a learning goal: BCrypt, refresh tokens, rotation, reuse detection) and also
has to accept tokens from a real identity provider, Microsoft Entra ID.

## Decision
- Local issuer: `POST /api/auth/login` returns an HS256 access token (15 minutes) and a single-use refresh token (7 days, stored hashed).
  Reusing a rotated refresh token revokes the whole token family and logs a security event.
- The refresh token is only ever sent in an `HttpOnly`, `Secure`, `SameSite=Strict` cookie limited to `/api/auth`, so page
  scripts can't read it and a reload keeps the user signed in. Refresh and logout also require an `X-Quotes-Auth` header
  as CSRF protection (added 2026-12-26).
- Entra: a second JwtBearer scheme validates v2.0 tokens (authority, issuer and audience from the tenant and app registration).
- A policy scheme picks the validator from the token's `iss` claim, read without checking the signature. That is safe
  because it only chooses *who validates*: a forged `iss` lands on a handler that rejects the signature.
- Authorization is claim-based policies (for example `can-write-quotes` needs the `quotes.write` scope, `scope` for local tokens and
  `scp` for Entra) plus owner-only handlers. A fallback policy requires a signed-in user, so a forgotten policy gives 401, not an open door.
- The Entra metadata and key download goes through a named, resilient `HttpClient` (see `ResilienceExtensions`).

## Consequences
- Two validators to keep correct, and two claim shapes (`sub` vs `oid`, `scope` vs `scp`), handled in one place (`ClaimsPrincipalExtensions`).
- The signing key must be 256 bits and is a secret (user-secrets locally, Key Vault in Azure); rotating it logs everyone out.
- A guard test fails if any mutating endpoint has no policy and is not explicitly public.
