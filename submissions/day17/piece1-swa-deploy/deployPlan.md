# Day 17 deploy plan: Angular on Static Web Apps with Managed Identity

## Goal

The Angular 21 app (`frontend/quotes-web`) live on Azure Static Web Apps (SWA), calling the Week-1 Quotes API with a managed-identity token, with no client secret stored and Lighthouse 95 or higher.

The custom domain is skipped for now: the app uses the default `azurestaticapps.net` URL.

## Current state (2026-12-25)

- API: Container App `quotes-api` in `rg-quotes-api-dev`, redeployed. A search with no matches returns `[]` and `X-Total-Count: 0`.
- URL: `https://quotes-api.agreeablemeadow-72ef804b.centralindia.azurecontainerapps.io`
- No Static Web App or Function app for this yet.
- Branch: `day17-piece1-static-web-apps`.

## Design

```
Browser -> Static Web App /api -> linked Function (managed identity) -> Quotes API
```

A browser cannot hold a managed identity, and SWA's built-in functions do not support one, so a separate Function app makes the call. Linking it needs the SWA Standard plan (paid, about $9 per month, plus Function usage).

## Endpoints forwarded

| Call | Token the API gets |
| --- | --- |
| `GET /api/quotes?page&size&search` | Managed identity |
| `GET /api/quotes/{id}` | Managed identity |
| `POST /api/quotes` | The signed-in user's |
| `POST /api/auth/login`, `refresh`, `logout` | None (the body carries the credentials or refresh token) |

The Function passes back the status, body and `X-Total-Count`.

## Known limits

- The API does not require the identity token, so its public reads can still be called directly.
- Not every call carries the identity token: the API takes one token per request.
- The API creates one user row for the Function's identity. That user cannot write quotes.

## Steps

Every code change and every command that creates or changes Azure resources needs approval first.

- [x] 0. Redeploy the API (`azd deploy quotes-api`).
- [x] 1. Write `brief.md`: target URL, endpoints, auth model, limits.
- [x] 2. Build the proxy Function in `src/QuotesProxy` (.NET 10) with `ManagedIdentityCredential`. Unit tests cover the route list and which token is sent.
- [x] 3. Frontend: the interceptor also sends the login token in `X-User-Token`, in case SWA overwrites `Authorization`.
- [ ] 4. API: log the calling app's ID for Entra tokens, test it, redeploy. Code and tests done; the redeploy is still to do.
  - After the redeploy, check that `CallerAppId` really appears in the Container App console logs.
- [x] 5. Add `public/robots.txt` and finish `public/staticwebapp.config.json`. Check both are in `dist/quotes-web/browser`.
- [ ] 6. Create the SWA (Standard), Function app, its identity and identity-based storage. Link the Function to the SWA.
  - Test the link with a Flex Consumption Function first. If it fails, stop and compare options with their cost. No plan that needs a storage key or other secret in app settings. Result (2026-12-25): the link works.
  - The Function needs a system-assigned identity and the `QuotesApi__BaseUrl` and `QuotesApi__ClientId` settings.
  - Connect the Function to Application Insights, so the proxy's error logs can be read. It sends them with its managed identity (`Monitoring Metrics Publisher` role).
- [ ] 7. Add the GitHub Actions workflow: test, build, deploy. Sign in with OIDC and read the SWA deployment token at run time.
- [ ] 8. Verify and record in `verification.md`.
- [ ] 9. Submit. After the mentor's review, delete the Static Web App to stop the charge.

## Verification

- [ ] The live URL loads, and refreshing `/quotes/1` works.
- [ ] List, search, paging, detail, login and add quote work.
- [ ] The API log shows the Function identity's app ID on a read. Compare `CallerAppId` with its application (client) ID, not its object (principal) ID.
- [ ] Calling the Function directly, bypassing SWA, is refused.
- [ ] No client secret in the repo, Function settings, SWA settings or GitHub.
- [ ] Lighthouse on the live URL, incognito: all four categories 95 or higher, report saved.

## Submit

- The brief.
- The workflow and SWA config.
- The auth wiring (Function and API change).
- The verification log, including the known limits and that the custom domain is not done.

## Custom domain: why the default URL

The app uses the default `azurestaticapps.net` URL, which has HTTPS and needs no domain purchase. 
- Costs money: buying a domain name. Azure does not charge extra to attach it to a Static Web App, and provides the certificate.
- Still paid with the default URL: the SWA Standard plan (about $9 per month), needed to link the Function.

## Custom domain, later

1. Get a domain whose DNS records you can edit.
2. In the Static Web App, add it under Custom domains.
3. Create the CNAME record Azure asks for at the DNS provider.
4. Wait for validation and the certificate, then rerun the checks on the new URL.
