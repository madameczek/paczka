# Deployment

Three images and a Kubernetes deployment for Docker Desktop.

| File | What |
|---|---|
| `api.Dockerfile` | REST API; build context = the repository root |
| `angular.Dockerfile` | Angular app on nginx, which passes `/api/` to the API; build context = `src/paczka-angular` |
| `blazor.Dockerfile` | Blazor WebAssembly app on nginx, the same way; build context = the repository root |
| `dockerdesktop/` | Kubernetes resources (kustomize), also a base for other clusters |

The containers run without root on a read-only file system. They keep no state: everything is in SQL Server.

## Docker Desktop

You need Kubernetes switched on in Docker Desktop and a database with points ([how](../src/paczka/db/README.md)) that the
containers can reach. SQL Server on the same machine is `host.docker.internal`; the login is a SQL login.

From the repository root:

```powershell
docker build -f deploy/api.Dockerfile -t paczka-api:0.2 .
docker build -f deploy/angular.Dockerfile -t paczka:0.3 src/paczka-angular
docker build -f deploy/blazor.Dockerfile -t paczka-blazor:0.3 .

# create deploy/dockerdesktop/secrets.env (below), then
kubectl --context docker-desktop apply -k deploy/dockerdesktop
```

| Address | What |
|---|---|
| http://localhost:8090 | the app (Angular) |
| http://localhost:8092 | the app (Blazor) |
| http://localhost:8091/scalar | API documentation |

After building an image again under the same tag, restart the pods:
`kubectl --context docker-desktop -n paczka rollout restart deployment`

Remove everything (the database stays): `kubectl --context docker-desktop delete -k deploy/dockerdesktop`

### Secrets

`secrets.env` is ignored by git. One `KEY=value` per line, values without quotes. kustomize makes a Secret of it, and a
changed file restarts the API at the next `apply`.

| Key | Needed | Meaning |
|---|---|---|
| `ConnectionStrings__Paczka` | yes | connection string with a SQL login |
| `Graylog__Address`, `Graylog__Port` | no | log server |
| `RateLimiting__ClientIpHeader` | no | header with the client's address, see [settings](../src/paczka/README.md#settings) |

Any other API setting can be added the same way.

## Another cluster

Make an overlay with `dockerdesktop/` as its base and change:

- the images (`images:` in kustomize) and the pull secret,
- the Services to `ClusterIP`,
- the Secret (its own `secrets.env`, `behavior: replace`),
- a route (Ingress or Gateway API) to the Services `paczka` and `paczka-blazor` (one is enough), and to `paczka-api` (port 8091) if the API has its own host.

Mind these:

- **Sign-in** – the app has no login. Put it in front, at the gateway or proxy.
- **Health** – `/health` is for the probes. nginx answers 404 for it; a route to `paczka-api` should allow only `/api`,
  `/scalar` and `/openapi`.
- **Rate limit** – behind a proxy set `RateLimiting__ClientIpHeader`, and make sure that nobody can bypass the proxy. The
  counters are in memory: with more than one API pod each has its own.

## Only an app's image

```powershell
docker run -p 8080:8080 -e API_UPSTREAM=http://host.docker.internal:5080 paczka:0.3
```

It expects an API on port 5080 of your machine.
