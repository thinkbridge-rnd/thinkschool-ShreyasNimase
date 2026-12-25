# Day 17 verification

Checked on 2026-12-25, about 14:42 to 14:57 UTC.

- Site: `https://icy-sky-00749f000.5.azurestaticapps.net`
- Deployed by: [`deploy-web` run 51799743279](https://github.com/thinkbridge-rnd/thinkschool-ShreyasNimase/actions/runs/51799743279), branch `day17-piece1-static-web-apps`, commit `1ffb8dd`, attempt 2, success

## Results

| Check | Result |
| --- | --- |
| Site and proxy deployed by GitHub Actions with OIDC | Pass |
| Quotes load through the site | Pass |
| API log shows the Function's identity on reads | Pass |
| Direct calls to the Function are refused | Pass |
| No secrets in the Function or SWA settings | Pass |
| No secrets in GitHub | Pass: the repository's Actions secrets list is empty |
| Login, logout and add quote on the live site | Pass |
| Search, in the browser | Pass |
| Load more, in the browser | Not tested live: it needs more than 20 quotes and there are 3. Covered by unit tests |
| Proxy error logs reach Application Insights | Not tested: startup and request logs arrive, but no error was triggered on the live site |
| Lighthouse 95 or higher in all four categories | Pass: 100 in all four |

## Quotes through the site

| Request to the site | Response |
| --- | --- |
| `GET /api/quotes?page=1&size=5` | 200, `X-Total-Count: 2` |
| `GET /api/quotes/1` | 200 |
| `GET /api/quotes?search=zzzznomatch` | 200, `[]`, `X-Total-Count: 0` |
| `GET /api/quotes?page=0` | 400 |
| `GET /api/quotes/999999` | 404 |
| `GET /api/collections/1` (not on the allowed list) | 404, and no such request in the API log |
| `POST /api/quotes`, signed out | 401 |
| `POST /api/auth/login`, unknown user | 401 |

In headless Chrome, `/`, `/quotes/1` and `/login` opened directly, showed their content with styles, and logged no console errors.
The security headers from `staticwebapp.config.json` are on the response. A missing file (`/missing.js`) returns 404.

The first request took about 6 seconds because the Function was idle. The next ones took about 1 to 1.5 seconds.

## Login and add quote

Done by hand on the live site. The Function's request log and the API's log show the same calls:

| Call | Response |
| --- | --- |
| `POST /api/auth/login` | 200 |
| `POST /api/auth/logout` | 204 |
| `POST /api/quotes`, signed in | 201, quote 3, now first in the list |

The 201 shows the user's token reaches the API in `X-User-Token`: signed out, the same call is a 401.

## Lighthouse

Live URL, home page, desktop, Lighthouse 13.6.0, 2026-12-25 20:24 IST. Report: [`lighthouse-live.pdf`](lighthouse-live.pdf).

| Performance | Accessibility | Best Practices | SEO |
| --- | --- | --- | --- |
| 100 | 100 | 100 | 100 |

First Contentful Paint 0.4 s, Largest Contentful Paint 0.4 s, Total Blocking Time 20 ms, Cumulative Layout Shift 0.002, Speed Index 0.8 s.

## Managed identity

The API's request log, read from the Container App console logs:

| Request | `CallerAppId` |
| --- | --- |
| `GET /api/quotes` | `d4c97573-e4f9-4989-930e-c3f5ec89f217` |
| `GET /api/quotes/1` | `d4c97573-e4f9-4989-930e-c3f5ec89f217` |
| `POST /api/quotes`, signed out | None, as expected |
| `POST /api/auth/login` | None, as expected |

This is the application (client) ID of the identity of `func-quotes-proxy-sn01`. Its object (principal) ID is `a2338961-6111-4602-9077-a68ebbf2413f`.

The API logs this ID only after it has validated the token.

## Direct calls to the Function

`https://func-quotes-proxy-sn01.azurewebsites.net/api/quotes`, bypassing the site:

| Request | Response |
| --- | --- |
| No token | 401 |
| Fake bearer token | 401 |
| Fake `x-ms-client-principal` header | 401 |

## Secrets

- **Function settings:** `AzureWebJobsStorage__accountName`, `QuotesApi__BaseUrl`, `QuotesApi__ClientId`, `APPLICATIONINSIGHTS_AUTHENTICATION_STRING`, `APPLICATIONINSIGHTS_CONNECTION_STRING`. No storage key or password. The connection string says where logs go, and Microsoft does not treat it as a secret.
- **SWA settings:** none.
- **Storage account:** key access is turned off.
- **Workflow:** uses three variables that hold IDs. It reads the SWA deployment token at run time, masks it and does not store it.

## Problem found on the way

The first deployment failed with `AuthorizationFailed`: the custom role had no `Microsoft.Web/sites/config/list/action`, which `az functionapp deployment source config-zip` uses to read the app settings. Adding it to the role fixed the second attempt.

## Known limits

- The API's reads are public, so they can still be called directly without the identity token.
- Not every call carries the identity token: adding a quote uses the signed-in user's token, and login, refresh and logout send none.
- The custom domain is not done. The site uses the default URL.
- Pull request previews are not set up. SWA links a Function only to the production environment.
