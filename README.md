# Paczka

A parcel-sending web app: choose a parcel size and a pick-up point, enter the sender and the recipient, check the
summary and get a PDF label. A proof of concept – domestic parcels, point to point, no payment and no user accounts.

## What it does

- **Sending in three steps** – details, summary, label. Going back keeps what was typed.
- **Pick-up points** – search by town, street, postcode or code (Polish letters optional), or choose on a map.
  A separate page lists the points of a town next to the map.
- **PDF label** – parcel number with a check digit, Code 128 barcode, sender, recipient and point. It is drawn on request
  from the saved parcel; no files are stored.
- **Optional services** – declared value, insurance, cash on delivery (at points that offer it).
- **Label preview** in the page; where the browser cannot show PDFs (Chrome on Android) it is drawn with pdf.js.
- **Polish and English**, switched without a reload. Checked with AXE (WCAG AA) on desktop and phone size.

## How it is built

```
browser ── Angular or Blazor app (nginx) ── /api ──► REST API (.NET) ── stored procedures ──► SQL Server
```

| Part | Technology | Details |
|---|---|---|
| Back-end | .NET 10, Minimal API, Dapper, FluentValidation, PDFsharp / MigraDoc, ZXing.Net | [src/paczka](src/paczka/README.md) |
| Database | SQL Server 2022, stored procedures, scripts that can be run again | [src/paczka/db](src/paczka/db/README.md) |
| Front-end | Angular 22 (signals, zoneless), Bootstrap, Leaflet | [src/paczka-angular](src/paczka-angular/README.md) |
| Second front-end | Blazor WebAssembly (.NET 10), the same screens on the same API | [src/paczka-blazor](src/paczka-blazor/README.md) |
| Deployment | Docker, Kubernetes (kustomize) | [deploy](deploy/README.md) |

### Modules of the back-end

| Module | Does |
|---|---|
| `Points` | the list of pick-up points, cached in memory; by town, by code, text search |
| `Labels` | checks a request, saves the parcel, draws the label, opens a label again |

## Worth a look

- **Sending twice creates one parcel.** The client sends an idempotency key; also under parallel calls the database
  decides ([procedures](src/paczka/db/003_procs.sql), [tests](src/paczka/db/tests/procs_test.sql)).
- **A label is opened with a secret token**, not with its guessable number. In the link it is after `#`, so it does not
  reach server logs.
- **Errors by field.** The API reports all wrong fields at once; the form shows each at its field, in the chosen language.
- **Two front-ends, one set of rules.** The Blazor app runs the validation attributes of the API contracts and takes its texts
  from the Angular dictionaries with a [source generator](src/paczka-blazor/Paczka.Blazor.TextGenerator/TextGenerator.cs); the same Playwright tests cover both.
- **Layers are folders, checked by tests** ([LayerRulesTests](src/paczka/tests/Paczka.Architecture.Tests/LayerRulesTests.cs)).
- **Rate limit** for creating labels, per client address, with the header of a CDN as an option.

## Run it

You need .NET 10 SDK, Node 24.15+, PowerShell 7, `sqlcmd` and SQL Server 2022. The repository has **no point data**:
load your own ([how](src/paczka/db/README.md#points)).

```powershell
dotnet user-secrets set --project src/paczka/Paczka.Api "ConnectionStrings:Paczka" "<connection string>"
pwsh tools/db.ps1 -Deploy                    # creates the database
# load points into dbo.Points

dotnet run --project src/paczka/Paczka.Api   # http://localhost:5080/scalar

cd src/paczka-angular                        # in a second terminal
npm ci
npm start                                    # http://localhost:4200
```

Or in containers: [deploy](deploy/README.md).

## Tests

| What | Command |
|---|---|
| .NET – unit, API, architecture | `dotnet test --solution Paczka.slnx` in `src/paczka` |
| SQL – procedures, on a throwaway database | `pwsh tools/db.ps1 -Test` |
| Angular – unit | `npx ng test --watch=false` in `src/paczka-angular` |
| Blazor – unit | `dotnet test --solution Paczka.Blazor.slnx` in `src/paczka-blazor` |
| End to end – Playwright, with accessibility checks, for both front-ends | `npm run e2e` in `src/paczka-angular` ([Blazor](src/paczka-blazor/README.md#tests)) |

## Security

The app has no login of its own. It is meant to run behind a gateway or proxy that signs users in. The label's token
protects a single label; it does not replace sign-in.

Connection strings and other secrets come from user-secrets or environment variables and are never in the repository.
Personal data is not written to logs.

## License

[MIT](LICENSE). The embedded Lato font has its own license, the
[SIL Open Font License](src/paczka/Paczka.Services/Labels/Infrastructure/Fonts/OFL.txt). Bootstrap, Leaflet,
Leaflet.markercluster and pdf.js in `src/paczka-blazor/Paczka.Blazor/wwwroot/lib` have their own (MIT, BSD 2-Clause, MIT,
Apache 2.0).

The logo (`favicon.ico` of both front-ends) is not covered by the MIT license: all rights reserved.
