# Quotes web

An Angular 21 app for the Quotes API in the repo root. Anyone can browse, search and open quotes. Signed in, you can add and delete your own quotes, list only yours, and group quotes into collections.
It is standalone-only and zoneless (no `zone.js`), uses signals for state, and uses the router with lazy routes, a sign-in guard and View Transitions. Generated with Angular CLI 21.

## Run it

You need Node `^20.19`, `^22.12` or `^24`, and the API running on `http://localhost:5011` (see the root [README](../../README.md)).

```powershell
cd frontend/quotes-web
npm ci
npm start      # http://localhost:4200
```

`/api` is forwarded to `http://localhost:5011` by `proxy.conf.json`, which only applies to `npm start`. The API has no CORS setup, so the browser must reach it on the same origin: through this proxy locally, and through the linked Function on Azure (see "On Azure").

| Command | What |
| --- | --- |
| `npm start` | Dev server with the proxy |
| `npm run build` | Production build into `dist/` (ignored by git) |
| `npm test -- --watch=false` | Vitest, once |

`.github/workflows/deploy-web.yml` runs the tests and the build before each deploy. `ci.yml` runs both on every push and on pull requests to `main`.

## On Azure

The app is hosted on Azure Static Web Apps. `/api` goes to the proxy Function in `src/QuotesProxy`, which calls the API. See [Frontend on Azure](../../docs/quotes-api.md#frontend-on-azure-static-web-apps--proxy-function).

- `public/staticwebapp.config.json` sends page routes such as `/quotes/1` to `index.html` and sets the security headers. `npm start` does not use it.
- Its Content Security Policy allows one inline script by hash: the `onload` that Angular's build adds to the stylesheet link. If an Angular upgrade changes that line, the global styles stop loading until the hash is updated.
- `public/robots.txt` lets search engines index the site.

## Lighthouse

Don't score `ng serve`, with or without `--configuration production`: it sends unminified, uncompressed JavaScript and scores much lower.

Run Lighthouse on the deployed Static Web Apps site, in an incognito window so browser extensions are left out. To measure locally, serve the `npm run build` output (`dist/quotes-web/browser`) from a server that compresses responses and forwards `/api` to the API. The repo doesn't include one.

## The API it uses

The list and the single quote are anonymous, so reading needs no sign-in. Every other quote and collection call needs a signed-in user.

| Call | Used for | Notes |
| --- | --- | --- |
| `GET /api/quotes?page=1&size=12&search=love` | The list and search | A bare array of `{ id, author, text, createdAtUtc }`, ordered by `id`, newest first. `search` is left out when empty, and is at most 100 characters. `page` must be 1 or more and `size` 1 to 100, otherwise 400. The `X-Total-Count` header is the number of matches. |
| `GET /api/quotes/mine?page=1&size=12` | The My quotes filter | Same parameters, body and `X-Total-Count` as the list, but only the signed-in user's quotes. 401 without a token. |
| `GET /api/quotes/{id}` | The detail | One `{ id, author, text, createdAtUtc, ownerId }`. A missing or soft-deleted quote is a 404 with a `ProblemDetails` body (401 and 403 too). |
| `POST /api/auth/login`, `refresh`, `logout` | Sign in and out | Login takes `{ email, password }`; login and refresh return `{ access_token, expires_in }` and set the refresh token as an `HttpOnly` cookie. `refresh` and `logout` need that cookie and an `X-Quotes-Auth` header; `refresh` answers 204 when there is no cookie. |
| `POST /api/quotes` | The form | Body `{ author, text }`, each 1 to 200 and 1 to 1000 characters after trimming. 201 with the saved quote. 400 has `errors.author` or `errors.text` (first failing field only). 401 without a valid token, 403 without `quotes.write`. |
| `DELETE /api/quotes/{id}` | Delete quote | 204. 403 if someone else added it, 404 if it is already gone. |
| `GET /api/collections` | `/collections` and the Add to collection panel | Your collections, `{ id, name, quoteIds }`, oldest first, not paged. |
| `POST /api/collections` | Create collection | Body `{ name }`, 3 to 80 characters after trimming. 201. |
| `GET`, `DELETE /api/collections/{id}` | One collection | `GET` returns `{ id, name, quotes }`. `DELETE` is 204 and keeps the quotes. 403 if it is not yours, 404 if missing. |
| `POST /api/collections/{id}/items`, `DELETE …/items/{quoteId}` | Add and remove a quote | The body of the `POST` is `{ quoteId }`. 400 for a duplicate or a full collection (50). 409 if it changed at the same moment. |

The `Quote` interface in `src/app/features/quotes/data/quote.model.ts` mirrors `QuoteResponse` in `src/QuotesApi/Dtos/QuoteDtos.cs`. TypeScript cannot check the real JSON, so a change to that DTO breaks the app at runtime, not at compile time.

`createdAtUtc` is UTC and the API sends it with a `Z` (for example `2026-12-22T18:41:30.6645722Z`). `parseUtc()` in `data/parse-utc.ts` is a safeguard: if a value ever arrives without a zone, it adds the `Z` so the date is not read as local time.

## Routes

| Route | Page | Sign-in |
| --- | --- | --- |
| `/` (also `/quotes`) | The list. Loaded eagerly. | No |
| `/quotes/new` | Create quote. Lazy. | Yes |
| `/quotes/:quoteId` | One quote. Lazy, so its code is a separate chunk. | No |
| `/collections` | Your collections. Lazy. | Yes |
| `/collections/new` | Create collection. Lazy. | Yes |
| `/collections/:collectionId` | One collection and its quotes. Lazy. | Yes |
| `/login?returnUrl=…` | Log in. Lazy. | No |
| anything else | Redirects to `/` | No |

`quotes/new` is listed before `quotes/:quoteId` on purpose, otherwise "new" would be read as a quote id.

The guard (`core/auth/auth-guard.ts`) sends a signed-out visitor to `/login?returnUrl=<the page they asked for>`, and login returns them there. `returnUrl` must be a path in this app; anything else falls back to `/` (`core/auth/return-url.ts`).

## Adding a quote

Anyone can browse and search. **Add Your Quote** in the home page banner is shown to everyone. Signed in, it opens `/quotes/new`. Signed out, it shows a "Log in required to add a quote." toast and stays on the list. Opening `/quotes/new` directly while signed out goes to `/login`, which says "Please log in to create a quote." and, after signing in (with the seed user from the root README), lands on the form. Opening the login page any other way shows no message.

- You stay signed in after a reload, for up to 7 days after the last refresh. The access token is kept in memory; the refresh token is in an `HttpOnly` cookie that scripts can't read. On startup the app calls `refresh` once. Public pages don't wait for it, so the header can show **Login** for a moment; protected pages do wait.
- Login, refresh and logout use a Web Lock, so two tabs never send one refresh token at the same time.
- Limits: reloading in the middle of a refresh can sign you out, and another open tab keeps its access token for up to 15 minutes after logout.
- When the access token expires (15 minutes), the next request gets a 401, the app refreshes once and retries. Concurrent requests share one refresh, because each refresh token works only once.
- Signed-in quote and collection requests carry the token in `Authorization` and in `X-User-Token`. Static Web Apps replaces `Authorization`, so the Function reads `X-User-Token`; the API reads only `Authorization`.
- **Logout** clears the access token and the cookie, revokes the refresh token on the API and shows a "Logged out successfully" toast.

## What it does

- **Login and logout** each confirm with a toast.
- **Header:** `shared/ui/app-header` sits above every page except login, with the QuoteHub logo and, signed out, **Login**. Signed in, it shows only a round button with the first letter of the email; it opens a small panel with the full email and **Logout**, and closes again on a second click, a click outside, Escape (focus returns to the button) or tabbing away. Logging out on a page that needs sign-in returns to the list.
- **Login page:** a centred card with email and password fields, a button to show the password and "Back to quotes" below it. Errors show only after **Log in** is pressed.
- **Home page:** a banner with "Add Your Quote" and "Your Collections" buttons, then "Explore Quotes" with the total (for example "124 total"), the search box and a grid of cards (3 columns, 2 on tablets, 1 on phones). Each card shows up to 3 lines of text, with the author and the age of the quote anchored at the bottom. "Showing 12 of 124" sits below the grid.
- **List:** loads page 1 (12 quotes). **Load more quotes** fetches the next page and appends it. A page shorter than 12, or reaching the total, ends the list, and ids already loaded are skipped.
- **List state is kept:** the quotes, the Load more pages, the search text and the scroll position live in `QuotesStore`, which is app-wide, so they survive opening a quote and coming back. Coming back sends no request, unless a quote was saved or deleted. Either marks the list stale, and it reloads page 1 the next time it opens. If the first load failed, coming back retries it. Only the store changes this state: components read it through read-only signals.
- **Create:** a typed reactive form in a card on `/quotes/new` (focus starts on the page heading, with "Back to Quotes" above it) with the same limits as the API. Counters show "0 / 200" and "0 / 1000" (screen readers also hear "characters"); **Cancel** goes back to the list without saving. Errors show only after **+ Add quote** is pressed, focus moves to the first invalid field, a second submit is ignored while saving, and on success you are taken back to the list (the form is replaced in history, so Back does not reopen it). The list reloads page 1, shows a "Quote added successfully" toast once, in the top-right corner (it closes after 5 seconds or with ×, and the time pauses while the pointer or focus is on it), and moves focus to the "Explore Quotes" heading. If saving fails you stay on the form with your text kept. Server error text is never shown.
- **My quotes:** **All quotes** and **My quotes** buttons sit beside the search box. Signed out, My quotes shows a "Log in required to see your quotes." toast. The buttons are always there, because appearing late would push the list down. Search and Load more follow the chosen one. With no quotes of your own it links to the add-a-quote page. Signing out, or signing in as someone else, drops the list and goes back to All quotes.
- **Search:** asks the API for matches by author or text across all quotes, 300 ms after you stop typing. A new term cancels the running request and starts again at page 1; Load more and Try again keep the term. The current results stay on screen while searching, and a status line shows the number of matches.
- **Detail page:** each quote in the list is a link to `/quotes/<id>`. The page shows text, author, id, created date, a breadcrumb and a **Copy Quote** button (text and author, confirmed by a toast) and, if you added the quote, a trash icon at the top right (**Delete quote**). Nobody else sees it. It asks for confirmation in a popup (the native `<dialog>`; Cancel or Escape closes it, and a failed delete shows its error inside). The page has its own tab title ("Quote by <author>"), a "Back to Quotes" link below the header, and moves focus to its heading when it opens.
- **Collections:** **Your Collections** in the home page banner opens `/collections`. Signed out, it shows a "Log in required to see your collections." toast and stays on the page. Signed in, the detail page has **Add to collection** beside Copy Quote. It opens a panel that loads your collections, marks the ones that already hold the quote or are full (50), and has a **Create new collection** button. It opens `/collections/new?quoteId=<id>`, which creates the collection, adds the quote and returns to it with a toast. `/collections` lists yours, with a **Create collection** button that opens `/collections/new`; saving returns to the list with a toast. `/collections/<id>` shows the quotes with a **Remove** button each, and a trash icon (**Delete collection**) that asks for confirmation, deletes it and returns to the list with a toast. The quotes are kept. Success shows a toast; a failure stays on the page as text. If the collection is created but adding the quote fails, you stay on the form and the button retries only the add, so it is not created twice.
- **Ids in the URL** (quotes and collections): the id is checked before any request. Only a whole number from 1 to 2147483647 is accepted; "abc", "0", "-1" and "1.5" show a friendly message and send nothing.
- **While loading:** the detail shows the text and author already in the list store, so there is something to animate into. A 404 or an error replaces it.
- **Stale responses:** a newer id cancels the older request, so an old quote never shows under a new one. A newer list load cancels an older one too.
- **States:** both the list and the detail handle loading, error (with Try again), empty and success. The detail also has a separate message for 404 and for a bad id (no retry). Raw server errors are never shown.
- **View Transitions:** opening a quote morphs its card into the detail page and back. Only the last opened quote has a `view-transition-name`. The animation is skipped under `prefers-reduced-motion`, and browsers without View Transitions just navigate.
- **Errors:** an interceptor turns every failed request into an `AppError` (`kind`, `status`, a fixed friendly `message`, and field `errors` on a 400). Components show the message; server text is never shown.
- **Retry:** only `GET`, only on status 0, 502, 503 or 504, up to 3 times, waiting about 0.5, 1 and 2 seconds with jitter. With `npm start`, a stopped API reaches the app as a 500 from the dev proxy, so it is not retried.
- **Layout:** the header stays at the top and only `<main>` below it scrolls, so the scrollbar starts under the header. Coming back to the list restores the position. The detail and add-a-quote pages are a single centred column and open at the top. All pages work down to 360px. The scrollbar's space is always reserved, so the page does not move when the quotes load. Below 68rem the list heading and quote count take their own row, so the count arriving after the load does not push the search box down (a layout shift).
- **Accessibility:** real links and buttons, visible focus, `role="status"` for loading and counts, `role="alert"` for errors, a spinner that stops under `prefers-reduced-motion`. Text colours were checked for WCAG AA contrast.

## Code map

```
src/app/
├── app.ts, app.config.ts, app.routes.ts
├── shared/ui/        app-header (top bar), toast, scroll-area (finds <main>)
├── features/auth/
│   └── login/         the /login page
├── core/
│   ├── auth/          session (access token in memory), authGuard, auth lock, safeReturnUrl, email from the token
│   ├── errors/        AppError and the HttpErrorResponse mapper
│   └── interceptors/  error mapping, token on /api/ requests, GET retry
└── features/quotes/
    ├── data/          quote.model.ts, quotes-api.ts (getPage, getQuote, create, delete),
    │                  collection.model.ts, collections-api.ts, collection-error.ts,
    │                  collection-name.ts, parse-id.ts,
    │                  quotes-store.ts (list state kept between pages),
    │                  added-ago.ts, parse-utc.ts
    ├── quote-hero/    the banner on the home page
    ├── quote-list/    the list, search, links, paging, scroll restore
    ├── quote-new/     the /quotes/new page around the form
    ├── quote-form/    the create form (reactive forms)
    ├── quote-detail/  the /quotes/:quoteId page (route param input, state signal, switchMap)
    ├── add-to-collection/  the panel on the quote page
    ├── collection-list/    the /collections page
    ├── collection-new/     the /collections/new page
    └── collection-detail/  the /collections/:collectionId page
```

Colours and the two font stacks (`--font-body` for the interface, `--font-quote` for quote text) are CSS variables in `src/styles.css`. Both use fonts already on the device, so nothing is downloaded.

## Tests

Vitest through `ng test`. They use `HttpTestingController`, so they never call the real API. They cover the API calls, the list states and links, the store (loading once, paging, search, keeping state), the detail states (loading with a store preview, success, 404, other error, retry, a new id that replaces a pending one, bad ids, `parseId` and `parseUtc`), My quotes (signed out, switching, signing out), the owner-only delete and its popup, adding to, listing, creating, removing from and deleting collections, the banner, the "Added ... ago" text, the add-a-quote page and form, sign-in, restoring the session, the auth lock, the guard and `safeReturnUrl` (including hostile values), the routes in `app.spec.ts` (the public detail page, the signed-out redirects and route order), the error mapper and the auth and retry interceptors.

## Known limits

- **Login** can show for a moment after a reload, until the session is restored, and **Add Your Quote** pressed in that moment says to log in. There is no registration, and a quote or a collection name can't be edited.
- A new quote is listed first (newest first). If a quote is added between two "Load more" clicks, the last quote of the previous page can come back at the start of the next page; the list skips repeated ids.
- Leaving `/quotes/new` discards a half-written quote.
- The list store never expires: a quote deleted elsewhere stays in the list until a new search or a page reload.
- The search term is not in the URL, so a reload or a shared link does not keep it.
- Offset paging can repeat or skip a quote if data changes between pages. Repeats are skipped, skips are not detected.
- A quote id above 2147483647 is rejected as invalid, to match the API's `int`. If ids ever become GUIDs, every link breaks.
- No contract tests check the app against the real API.
