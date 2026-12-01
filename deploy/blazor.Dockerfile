# syntax=docker/dockerfile:1
# Image of the Blazor WebAssembly app, served by nginx; nginx also passes /api/ to the REST API,
# so the browser talks to one host only (no CORS).
# Build context = the repo ROOT (the app uses Paczka.Contracts and the texts of the Angular app):
#   docker build -f deploy/blazor.Dockerfile -t paczka-blazor:<tag> .
# Run: API_UPSTREAM = base address of the API (default http://paczka-api – the K8s Service name):
#   docker run -p 8082:8080 -e API_UPSTREAM=http://host.docker.internal:5080 paczka-blazor:<tag>
# Non-root nginx on port 8080.

# ---- build: wasm-tools relinks the runtime (smaller download); it needs python ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
RUN apt-get update -qq && apt-get install -y -qq --no-install-recommends python3 \
    && rm -rf /var/lib/apt/lists/* \
    && dotnet workload install wasm-tools
WORKDIR /src/src
COPY src/paczka/Directory.Build.props src/paczka/Directory.Packages.props paczka/
COPY src/paczka/Paczka.Contracts/ paczka/Paczka.Contracts/
COPY src/paczka-angular/src/app/core/i18n/ paczka-angular/src/app/core/i18n/
COPY src/paczka-blazor/ paczka-blazor/
WORKDIR /src/src/paczka-blazor
# Environment: Production; tests of the published app build with Development
ARG APP_ENVIRONMENT=Production
RUN dotnet publish Paczka.Blazor/Paczka.Blazor.csproj -c Release -o /app \
    -p:InvariantTimezone=true -p:WasmApplicationEnvironmentName=$APP_ENVIRONMENT

# ---- runtime: unprivileged nginx (runs as user 101, listens on 8080) ----
FROM nginxinc/nginx-unprivileged:1.28-alpine AS runtime
# the nginx image turns templates/*.template into conf.d/*.conf at start, filling ${API_UPSTREAM}
ENV API_UPSTREAM=http://paczka-api
COPY --from=build /app/wwwroot /usr/share/nginx/html
COPY src/paczka-blazor/nginx/default.conf.template /etc/nginx/templates/default.conf.template
EXPOSE 8080
