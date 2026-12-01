# Front-end – Angular app

Angular 22 (standalone components, signals, zoneless), Bootstrap 5.3, Leaflet with marker clusters. Needs **Node 24.15 or
newer**.

## Run

```bash
npm ci        # installs exactly what package-lock.json says
npm start     # http://localhost:4200
```

The API must run on port 5080: see [the back-end](../paczka/README.md).

## Pages

| Path | Page |
|---|---|
| `/` | sending: step 1 details, step 2 summary (`?step=summary`) |
| `/labels/{parcelNumber}#{token}` | step 3 and the link to a label: number, price, PDF |
| `/points` | points of a town, list and map |

A "fill in test data" button is shown in development only.

## Structure (`src/app`)

| Folder | Has |
|---|---|
| `core/` | `parcel-api.ts` (all API calls), `models.ts` (API types), `api-errors.ts` (API errors → form fields), `box-sizes.ts` |
| `core/i18n/` | texts in `pl.ts` and `en.ts`, the language switch |
| `labels/` | form, summary, stepper, label page, form validators |
| `points/` | point search, list with map, map pop-up |

**Texts:** every text has a key in both files; a missing key is a compile error. Add the text to `pl.ts` and `en.ts`, use
`t('key')` in the template.

**Sizes and prices** are in `core/box-sizes.ts` and must match `SizeCards.cs` in the back-end.

## Where the API address comes from

`apiBaseUrl` is set at **build time** in `src/environments/`:

| File | Used by | Value |
|---|---|---|
| `environment.development.ts` | `npm start` | `http://localhost:5080/api/v1` (the API allows this origin with CORS) |
| `environment.ts` | `npm run build` | `/api/v1` – same host as the page |

In production the web server passes `/api/` on to the API. The container does it with nginx
([nginx/default.conf.template](nginx/default.conf.template)); its target is the environment variable `API_UPSTREAM`, filled
in when the container starts. So one image fits every environment. With another web server: serve the files, pass `/api/`
on, and answer unknown paths with `index.html`.

## Build

```bash
npm run build       # → dist/paczka/browser, static files
```

The image: [deploy](../../deploy/README.md).

## Tests

```bash
npx ng test --watch=false          # unit tests (Vitest)
npx playwright install chromium    # once
npm run e2e                        # end to end (Playwright), desktop and phone size, with AXE checks
```

The end-to-end tests start the API and the app, or use the running ones. They need a database with points and **save two
parcels** in it per run. They take their points from the API; some in Kraków must offer
cash on delivery and some not ([seed](../paczka/db/README.md#points)). Do not run them several times within a minute against an API with
the default rate limit.
