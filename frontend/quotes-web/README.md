# Quotes web

An Angular 21 app that shows the quotes from the Quotes API in the repo root: a list on one side and the selected quote's details on the other.
It is standalone-only and zoneless (no `zone.js`), uses signals for state and has no routing in use. Generated with Angular CLI 21.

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

Both calls are anonymous, so there is no login in the app.

| Call | Used for | Notes |
| --- | --- | --- |
| `GET /api/quotes?page=1&size=20` | The list | A bare array of `{ id, author, text, createdAtUtc }`, ordered by `id`. `page` must be 1 or more and `size` 1 to 100, otherwise 400. The API gives no total count. |
| `GET /api/quotes/{id}` | The detail | One `{ id, author, text, createdAtUtc }`. A missing or soft-deleted quote is a 404 with an empty body. |

The `Quote` interface in `src/app/features/quotes/data/quote.model.ts` mirrors `QuoteResponse` in `src/QuotesApi/Dtos/QuoteDtos.cs`. TypeScript cannot check the real JSON, so a change to that DTO breaks the app at runtime, not at compile time.

`createdAtUtc` is UTC but arrives without a `Z` (for example `2026-12-21T04:42:35.5394131`). `parseUtc()` in `quote-detail.ts` adds the `Z` so the date shows correctly in the viewer's time zone.

## What it does

- **List:** loads page 1 (20 quotes). **Load more** fetches the next page and appends it. A page shorter than 20 ends the list, and ids already loaded are skipped. Refresh goes back to page 1.
- **Search:** filters the quotes that are already loaded, by author or text. It does not search the database, and the page says so while more pages exist.
- **Selection:** each quote is a button (`aria-pressed` marks the selected one). Selecting one shows it in the detail panel: text, author, id and created date.
- **Stale responses:** a newer selection cancels the older request, so an old quote never shows under a new selection. A newer Refresh cancels an older one too.
- **States:** both the list and the detail handle loading, error (with Try again), empty and success. The detail also has "Select a quote" before any selection and a separate message for 404 (no retry). Raw server errors are never shown.
- **Layout:** the page is one screen tall and only the list scrolls. Detail and list sit side by side from 48rem wide and stack (detail first) below that, down to 360px.
- **Accessibility:** real buttons, visible focus, `role="status"` for loading and counts, `role="alert"` for errors, a spinner that stops under `prefers-reduced-motion`. Text colours were checked for WCAG AA contrast.

## Code map

```
src/app/
├── app.ts, app.config.ts, app.routes.ts
└── features/quotes/
    ├── data/          quote.model.ts, quotes-api.ts (getPage, getQuote)
    ├── quote-list/    the list, search, selection, paging
    └── quote-detail/  the detail panel (input id, state signal, switchMap)
```

Colours and shared state colours are CSS variables in `src/styles.css`.

## Tests

Vitest through `ng test`. They use `HttpTestingController`, so they never call the real API. They cover the API calls, the list states, selection, paging, and the detail states (loading, success, 404, other error, retry, a selection that replaces a pending one, and `parseUtc`).

## Known limits

- Search covers loaded quotes only. A real search needs a query parameter on the API.
- The list shows no total, because the API returns a bare array.
- Offset paging can repeat or skip a quote if data changes between pages. Repeats are skipped, skips are not detected.
- A selected quote that is not in the refreshed first page is deselected.
- No contract tests check the app against the real API.
