# Day 17 brief: Angular on Static Web Apps with Managed Identity

## Goal

Deploy the Angular 21 app (`frontend/quotes-web`) to Azure Static Web Apps (SWA). It reads quotes from the Week-1 API with a managed-identity token. No client secret is stored anywhere, and Lighthouse scores 95 or higher in all four categories.

## Target

- Site: `https://icy-sky-00749f000.5.azurestaticapps.net`
- API: `https://quotes-api.agreeablemeadow-72ef804b.centralindia.azurecontainerapps.io`

## Design

```
Browser -> Static Web App /api -> linked Function (managed identity) -> Quotes API
```

A browser cannot hold a managed identity, and SWA's built-in functions do not support one. A separate Function app gets the token on the server and calls the API.

## Endpoints

The Function forwards only these calls. Anything else is a 404.

| Call | Token sent to the API | API responses |
| --- | --- | --- |
| `GET /api/quotes?page&size&search` | Managed identity | 200 with `X-Total-Count`, 400 |
| `GET /api/quotes/{id}` | Managed identity | 200, 404 |
| `POST /api/quotes` | The signed-in user's | 201, 400, 401, 403 |
| `POST /api/auth/login` | None | 200, 400, 401 |
| `POST /api/auth/refresh` | None | 200, 400, 401 |
| `POST /api/auth/logout` | None | 204, 400 |

API limits: `page` is 1 or more, `size` is 1 to 100, `search` is at most 100 characters.

## Auth model

- **Reads:** the Function uses `ManagedIdentityCredential` to request a token for `api://1ba132d4-945e-4999-848d-cf21c3d8ee87/.default`. The API already validates Entra tokens for that audience.
- **Writes:** the quote must belong to the person who added it, so the user's own token is sent, not the Function's.
- **`X-User-Token`:** SWA replaces the `Authorization` header on calls to its API ([Azure/static-web-apps #158](https://github.com/Azure/static-web-apps/issues/158)). The browser therefore also sends the user's token in `X-User-Token`, and the Function never forwards the incoming `Authorization` header.
- **Deployment:** GitHub Actions signs in to Azure with OIDC, so GitHub stores no Azure password.

## Limits

- The API's reads are public, so they can still be called directly without the identity token.
- Not every call carries the identity token, because the API takes one token per request.
- The API creates one user row for the Function's identity. That user cannot write quotes.
- The custom domain is not done. The site uses the default URL.
- SWA links a Function only to the production environment, so pull request previews have no API.

## Done when

- The live site loads, and refreshing `/quotes/1` works.
- List, search, paging, detail, login and add quote work.
- The API log shows the Function identity's app ID on a read.
- Calling the Function directly, bypassing SWA, is refused.
- No client secret exists in the repo, the Function settings, the SWA settings or GitHub.
- Lighthouse on the live URL is 95 or higher in all four categories.
