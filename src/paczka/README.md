# Back-end – REST API

.NET 10, Minimal API, SQL Server through stored procedures (Dapper). The solution is `Paczka.slnx`; package versions are
in `Directory.Packages.props`.

## Projects

| Project | Role | May use |
|---|---|---|
| `Paczka.Contracts` | request and response types with their field rules | – |
| `Paczka.Services` | modules `Points` and `Labels` | Contracts |
| `Paczka.Api` | endpoints, errors, logging, rate limit | Contracts, Services |
| `db/` | SQL scripts, see [db/README.md](db/README.md) | – |
| `tests/` | one test project per project, architecture tests, shared test data | all |

A module has the folders `Domain` (rules without I/O), `Core` (handlers and the interfaces they need) and
`Infrastructure` (Dapper, PDF); it creates only those it needs. The architecture tests check that dependencies point
inwards. Handlers are plain classes, one per query or command, without a mediator.

## Endpoints

| Method and path | Does |
|---|---|
| `GET /api/v1/points?city=` | points, all or of one town |
| `GET /api/v1/points/search?q=` | text search, 3+ characters, at most 20 points |
| `GET /api/v1/points/{pointCode}` | one point |
| `GET /api/v1/cities` | towns that have points |
| `POST /api/v1/labels` | creates a parcel and its label; header `Idempotency-Key` (a UUID) |
| `GET /api/v1/labels/{parcelNumber}` | the label again; header `Label-Token` from the answer of POST |
| `GET /health` | the process answers (the database is not checked) |

Documentation page: `/scalar`, document: `/openapi/v1.json` (both only with `OpenApi:Enabled`). Sample requests:
[Paczka.Api.http](Paczka.Api/Paczka.Api.http).

### Errors

All errors are `ProblemDetails`.

| Status | When |
|---|---|
| 400 | wrong fields, all at once in `errors` |
| 404 | unknown point; unknown label, or a missing or wrong token |
| 422 | a business rule, with a `code` such as `POINT_NOT_FOUND`, `COD_NOT_AVAILABLE` or `IDEMPOTENCY_KEY_REUSED` |
| 429 | too many labels from one client, `code` = `RATE_LIMITED`, header `Retry-After` |
| 503 | the database cannot be reached |

### Idempotency and the label token

- The same key with the same data returns the first parcel; with other data it is 422.
- The answer of POST has a token. The label can be read again only with it. Both travel in headers, never in the URL.

## Run

```powershell
dotnet user-secrets set --project Paczka.Api "ConnectionStrings:Paczka" "<connection string>"
dotnet run --project Paczka.Api     # http://localhost:5080/scalar
```

The database must exist and have points: [db/README.md](db/README.md).

## Settings

Environment variables use `__` for `:` (`ConnectionStrings__Paczka`).

| Key | Default | Meaning |
|---|---|---|
| `ConnectionStrings:Paczka` | – (required) | SQL Server; only from user-secrets or the environment |
| `OpenApi:Enabled` | `false`, in Development `true` | `/scalar` and `/openapi` |
| `Cors:AllowedOrigins` | `http://localhost:4200` | only for a browser app on another host |
| `RateLimiting:PermitLimit` | `10` | labels one client may create per window; rejected attempts count too |
| `RateLimiting:WindowSeconds` | `60` | length of the window |
| `RateLimiting:ClientIpHeader` | empty | header with the client's address, e.g. of a CDN |
| `Graylog:Address`, `Graylog:Port` | empty, `5555` | log server; empty = console only |

**`ClientIpHeader`:** empty means the address of the connection, so behind a proxy all clients share one limit. Set it only
if the proxy overwrites the header and cannot be bypassed; otherwise a client can choose its address.

## Good to know

- Points are loaded once and cached for 5 minutes; new points show up within that time.
- Logs have request lines only – no bodies, names, phones or e-mails.
- The label font is Lato, embedded ([licence](Paczka.Services/Labels/Infrastructure/Fonts/OFL.txt)). PDFsharp and MigraDoc
  are pinned to one version on purpose.

## Tests

```powershell
dotnet test --solution Paczka.slnx
```

They need no database: the stores are replaced by fakes. The procedures have their own tests in `db/tests`.
