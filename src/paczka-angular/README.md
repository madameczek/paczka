# paczka-angular – SPA on the REST API

Angular 22 single-page app on our REST API (`/api/v1`): points by city → map (Leaflet, clusters) ↔ list →
sender / recipient form → label PDF. UI in Polish. Needs **Node ≥ 24.15**.

## Run locally

```bash
npm ci        # installs node_modules from package-lock.json
npm start     # ng serve → http://localhost:4200
```

The API must run on port 5080 (in `src/paczka`: `dotnet run --project Paczka.Api`; it needs a database,
see `src/paczka/db/README.md`).

## Configuration – where the API address comes from

The app has one setting: the API base address `apiBaseUrl`. It is set **at build time**; the real API address is
decided by whoever serves the app.

### 1. Build time – `src/environments/`

| File | Used by | `apiBaseUrl` |
|---|---|---|
| `environment.development.ts` | `npm start` (`ng serve`) | `http://localhost:5080/api/v1` – the API directly |
| `environment.ts` | `npm run build` (production) | `/api/v1` – relative, same host as the page |

`angular.json` (`fileReplacements`) picks the file per configuration. The value is compiled into the JS bundle –
changing it needs a new build. The same files hold `production`, which hides the "Fill test data" button in
production builds.

### 2. Run time – nginx in the container

The production build calls the relative `/api/v1`, so the web server forwards `/api/` to the API
(`nginx/default.conf.template`, `location /api/`). The target is the env var **`API_UPSTREAM`**:

- default `http://paczka-api` (the K8s Service name, set in `deploy/angular.Dockerfile`);
- override at start:
  `docker run -p 8081:8080 -e API_UPSTREAM=http://host.docker.internal:5080 paczka-angular:1.0`

The nginx image fills `${API_UPSTREAM}` into the config when the container starts – one image for every
environment. nginx also serves client-side routes (`/points`, `/labels/new` …) from `index.html` and answers the
probe `/healthz`.

### 3. API side – CORS

- Development: the SPA on `:4200` calls `:5080` directly, so the API allows that origin – `Cors:AllowedOrigins` in
  `src/paczka/Paczka.Api/appsettings.json` (`http://localhost:4200`).
- Production behind nginx: page and API share one host – no CORS needed.

**Deploying elsewhere:** build once and run the container with `API_UPSTREAM` pointing at your API. With another
web server, forward `/api/` to the API the same way. To call an API on another host directly instead: change
`apiBaseUrl` in `environment.ts`, rebuild, and add the page's origin to `Cors:AllowedOrigins`.

## Build and deploy

```bash
npm ci
npm run build             # → dist/paczka-angular/browser
```

Only `dist/paczka-angular/browser/` is deployed – static files for any web server (with the `/api/` forwarding
above). `deploy/angular.Dockerfile` does the same itself (`npm ci` → build → `browser/` + `nginx/default.conf.template`
into nginx), so for Docker you ship the source and build the image from it.

`node_modules` is **not** recreated by the build – `ng build` needs it; `npm ci` recreates it from
`package-lock.json` (exact versions), so the lock file must always be shipped.

## Tests

```bash
npx ng test --watch=false     # Vitest unit tests
npx playwright install chromium   # once, for the e2e tests
npm run e2e                   # Playwright e2e (desktop + phone, AXE checks); starts the API and ng serve or reuses them
```

The full-flow e2e test creates one parcel in the dev database per run.

## Source distribution – what to leave out

| Folder / file | What it is | Recreated by |
|---|---|---|
| `node_modules/` (~300 MB) | installed packages | `npm ci` |
| `dist/` | build output | `npm run build` |
| `.angular/` | build cache | the build |
| `e2e-report/`, `e2e-results/` | Playwright reports and traces | `npm run e2e` |
| `LEARNING-NOTES.md` | private notes – never distribute | – |
| `.vscode/`, `CLAUDE.md` | editor settings, agent instructions (optional) | – |

Keep: `src/`, `public/`, `e2e/`, `nginx/`, `package.json`, `package-lock.json`, `angular.json`, `tsconfig*.json`,
`playwright.config.ts`, `.editorconfig`, `.prettierrc`, this README. Most of the left-out items are git-ignored, so
export from git (e.g. `git archive`) rather than zipping the folder – `LEARNING-NOTES.md` is excluded only in this
checkout (`.git/info/exclude`).
