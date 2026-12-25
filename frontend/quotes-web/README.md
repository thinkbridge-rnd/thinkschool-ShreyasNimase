# Quotes web

An Angular 21 app that shows the quotes from the Quotes API in the repo root: a public list, a page for each quote, and a page to add a quote.
It is standalone-only and zoneless (no `zone.js`), uses signals for state, and uses the router with lazy routes, a sign-in guard and View Transitions. Generated with Angular CLI 21.

## Run it

You need Node `^20.19`, `^22.12` or `^24`, and the API running on `http://localhost:5011` (see the root [README](../../README.md)).

```powershell
cd frontend/quotes-web
npm ci
npm start      # http://localhost:4200
```

`/api` is forwarded to `http://localhost:5011` by `proxy.conf.json`, which only applies to `npm start`. The API has no CORS setup, so a build served from another origin needs a backend change first.

| Command | What |
| --- | --- |
| `npm start` | Dev server with the proxy |
| `npm run build` | Production build into `dist/` (ignored by git) |
| `npm test -- --watch=false` | Vitest, once |

CI does not run the frontend yet.

## The API it uses

The two `GET` calls are anonymous. `POST` needs a signed-in user (see "Adding a quote"). The app still asks you to sign in before it opens a quote page, but that is only a screen guard: the API itself does not require a token to read a quote.

| Call | Used for | Notes |
| --- | --- | --- |
| `GET /api/quotes?page=1&size=20&search=love` | The list and search | A bare array of `{ id, author, text, createdAtUtc }`, ordered by `id`, newest first. `search` is left out when empty, and is at most 100 characters. `page` must be 1 or more and `size` 1 to 100, otherwise 400. The `X-Total-Count` header is the number of matches. |
| `GET /api/quotes/{id}` | The detail | One `{ id, author, text, createdAtUtc }`. A missing or soft-deleted quote is a 404 with a `ProblemDetails` body (401 and 403 too). |
| `POST /api/auth/login`, `refresh`, `logout` | Sign in and out | Login takes `{ email, password }`; login and refresh return `{ access_token, refresh_token, expires_in }`. |
| `POST /api/quotes` | The form | Body `{ author, text }`, each 1 to 200 and 1 to 1000 characters after trimming. 201 with the saved quote. 400 has `errors.author` or `errors.text` (first failing field only). 401 without a valid token, 403 without `quotes.write`. |

The `Quote` interface in `src/app/features/quotes/data/quote.model.ts` mirrors `QuoteResponse` in `src/QuotesApi/Dtos/QuoteDtos.cs`. TypeScript cannot check the real JSON, so a change to that DTO breaks the app at runtime, not at compile time.

`createdAtUtc` is UTC and the API sends it with a `Z` (for example `2026-12-22T18:41:30.6645722Z`). `parseUtc()` in `quote-detail.ts` is a safeguard: if a value ever arrives without a zone, it adds the `Z` so the date is not read as local time.

## Routes

| Route | Page | Sign-in |
| --- | --- | --- |
| `/` (also `/quotes`) | The list. Loaded eagerly. | No |
| `/quotes/new` | Add a quote. Lazy. | Yes |
| `/quotes/:quoteId` | One quote. Lazy, so its code is a separate chunk. | Yes |
| `/login?returnUrl=…` | Log in. Lazy. | No |
| anything else | Redirects to `/` | No |

`quotes/new` is listed before `quotes/:quoteId` on purpose, otherwise "new" would be read as a quote id.

The guard (`core/auth/auth-guard.ts`) sends a signed-out visitor to `/login?returnUrl=<the page they asked for>`, and login returns them there. `returnUrl` must be a path in this app; anything else falls back to `/` (`core/auth/return-url.ts`).

## Adding a quote

Anyone can browse and search. **Add a quote** opens `/quotes/new`: a signed-out visitor goes to `/login` first and, after signing in (with the seed user from the root README), lands on the form.

- The access and refresh tokens are kept in memory only, so reloading the page signs you out.
- When the access token expires (15 minutes), the next request gets a 401, the app refreshes once and retries. Concurrent requests share one refresh, because each refresh token works only once.
- **Log out** clears the tokens and revokes the refresh token on the API.

## What it does

- **List:** loads page 1 (20 quotes). **Load more** fetches the next page and appends it. A page shorter than 20 ends the list, and ids already loaded are skipped. Refresh goes back to page 1.
- **List state is kept:** the quotes, the Load more pages, the search text and the scroll position live in `QuotesStore`, which is app-wide, so they survive opening a quote and coming back. Coming back sends no request, unless Refresh was pressed or a quote was saved. Saving marks the list stale, and it reloads page 1 the next time it opens. If the first load failed, coming back retries it. Only the store changes this state: components read it through read-only signals.
- **Create:** a typed reactive form on `/quotes/new` (focus starts on the page heading) with the same limits as the API. Errors show after a field is left or on submit, focus moves to the first invalid field, a second submit is ignored while saving, and on success you are taken back to the list (the form is replaced in history, so Back does not reopen it). The list reloads page 1, shows "Quote N added successfully" once with a Dismiss button, and moves focus to the "Quotes" heading. If saving fails you stay on the form with your text kept. Server error text is never shown.
- **Search:** asks the API for matches by author or text across all quotes, 300 ms after you stop typing. A new term cancels the running request and starts again at page 1; Load more, Refresh and Try again keep the term. The current results stay on screen while searching, and the status line shows the number of matches.
- **Detail page:** each quote in the list is a link to `/quotes/<id>`. The page shows text, author, id and created date, has its own tab title ("Quote by <author>"), a "Back to quotes" link, and moves focus to its heading when it opens.
- **Quote id in the URL:** the id is checked before any request. Only a whole number from 1 to 2147483647 is accepted; "abc", "0", "-1" and "1.5" show a friendly message and send nothing.
- **While loading:** the detail shows the text and author already in the list store, so there is something to animate into. A 404 or an error replaces it.
- **Stale responses:** a newer id cancels the older request, so an old quote never shows under a new one. A newer Refresh cancels an older one too.
- **States:** both the list and the detail handle loading, error (with Try again), empty and success. The detail also has a separate message for 404 and for a bad id (no retry). Raw server errors are never shown.
- **View Transitions:** opening a quote morphs its card into the detail page and back. Only the last opened quote has a `view-transition-name`. The animation is skipped under `prefers-reduced-motion`, and browsers without View Transitions just navigate.
- **Errors:** an interceptor turns every failed request into an `AppError` (`kind`, `status`, a fixed friendly `message`, and field `errors` on a 400). Components show the message; server text is never shown.
- **Retry:** only `GET`, only on status 0, 502, 503 or 504, up to 3 times, waiting about 0.5, 1 and 2 seconds with jitter. With `npm start`, a stopped API reaches the app as a 500 from the dev proxy, so it is not retried.
- **Layout:** the list page is one screen tall and only the list scrolls. The detail and add-a-quote pages are a single centred column, down to 360px.
- **Accessibility:** real links and buttons, visible focus, `role="status"` for loading and counts, `role="alert"` for errors, a spinner that stops under `prefers-reduced-motion`. Text colours were checked for WCAG AA contrast.

## Code map

```
src/app/
├── app.ts, app.config.ts, app.routes.ts
├── features/auth/
│   └── login/         the /login page
├── core/
│   ├── auth/          session tokens in memory, authGuard, safeReturnUrl
│   ├── errors/        AppError and the HttpErrorResponse mapper
│   └── interceptors/  error mapping, token on /api/ requests, GET retry
└── features/quotes/
    ├── data/          quote.model.ts, quotes-api.ts (getPage, getQuote, create),
    │                  quotes-store.ts (list state kept between pages)
    ├── quote-list/    the list, search, links, paging, scroll restore
    ├── quote-new/     the /quotes/new page around the form
    ├── quote-form/    the create form (reactive forms)
    └── quote-detail/  the /quotes/:quoteId page (route param input, state signal, switchMap)
```

Colours and shared state colours are CSS variables in `src/styles.css`.

## Tests

Vitest through `ng test`. They use `HttpTestingController`, so they never call the real API. They cover the API calls, the list states and links, the store (loading once, paging, search, keeping state), the detail states (loading with a store preview, success, 404, other error, retry, a new id that replaces a pending one, bad ids, `parseQuoteId` and `parseUtc`), the add-a-quote page and form, sign-in, the guard and `safeReturnUrl` (including hostile values), the routes in `app.spec.ts` (signed-out redirects and route order), the error mapper and the auth and retry interceptors.

## Known limits

- A reload signs you out, and a reload on `/quotes/1` or `/quotes/new` lands on `/login` first. There is no registration.
- The sign-in guard on the quote pages is only a screen guard; `GET /api/quotes/{id}` is open on the API.
- A new quote is listed first (newest first). If a quote is added between two "Load more" clicks, the last quote of the previous page can come back at the start of the next page; the list skips repeated ids.
- Leaving `/quotes/new` discards a half-written quote.
- The list store never expires: a quote deleted elsewhere stays in the list until Refresh.
- The search term is not in the URL, so a reload or a shared link does not keep it.
- Offset paging can repeat or skip a quote if data changes between pages. Repeats are skipped, skips are not detected.
- A quote id above 2147483647 is rejected as invalid, to match the API's `int`. If ids ever become GUIDs, every link breaks.
- No contract tests check the app against the real API.
