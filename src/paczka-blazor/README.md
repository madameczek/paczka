# Second front-end – Blazor WebAssembly app

The same screens as the [Angular app](../paczka-angular/README.md), on the same API, written in C#. Standalone Blazor
WebAssembly (.NET 10): static files only, no .NET server. Bootstrap 5.3, Leaflet with marker clusters.

## Run

```powershell
dotnet run --project Paczka.Blazor    # http://localhost:4300
```

The API must run on port 5080: see [the back-end](../paczka/README.md).

## Projects

| Project | Has |
|---|---|
| `Paczka.Blazor` | the app |
| `Paczka.Blazor.TextGenerator` | source generator: texts of the Angular app → C# |
| `tests/Paczka.Blazor.Tests` | unit tests |

| Folder of `Paczka.Blazor` | Has |
|---|---|
| `Core/` | `ParcelApi` (all API calls), `ApiErrors` (API errors → form fields), `I18n` (texts, language switch), amounts, sizes |
| `Labels/` | form, summary, stepper, label page |
| `Points/` | point search, list with map, map pop-up |
| `wwwroot/` | page, styles, `app.js` and `points-map.js` (JavaScript interop), libraries |

## Shared with the rest

- **Types and rules** come from [`Paczka.Contracts`](../paczka/Paczka.Contracts). The contract records cannot be changed
  after creation, so the inputs bind to `LabelForm`; a request is made from it and the request's own attributes are run.
- **Texts** are read at build time from `pl.ts` and `en.ts` of the Angular app. Every key becomes a constant
  (`form.heading` → `Key.FormHeading`), so a wrong key does not compile.
- **Sizes and prices** are copied (`Core/SizeCards.cs`) and must match `SizeCards.cs` in the back-end.

## Where the API address comes from

`wwwroot/appsettings.Development.json` has `http://localhost:5080/api/v1/` (the API allows this origin with CORS).
Otherwise the app calls `api/v1` on its own host, and [nginx](nginx/default.conf.template) passes that on to the API.

## Download size

The .NET runtime is part of the download, so the first visit loads much more than the Angular app; later visits load
nothing again. To keep it small, the app has no culture data (so `CityComparer` of the contracts does not work here), and
the image build also leaves out time zones and relinks the runtime with the `wasm-tools` workload.

The image: [deploy](../../deploy/README.md).

## Tests

```powershell
dotnet test --solution Paczka.Blazor.slnx
```

The end-to-end tests are those of the Angular app. They need the "fill in test data" button, so run the app in development,
then, in `src/paczka-angular`:

```powershell
$env:E2E_BASE_URL = 'http://localhost:4300'
npm run e2e
```

The same notes apply as [there](../paczka-angular/README.md#tests): the tests save parcels in the connected database.
