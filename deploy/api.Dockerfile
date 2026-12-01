# syntax=docker/dockerfile:1
# Image of the REST API (Paczka.Api: /api/v1, /scalar).
# Build context = the repo ROOT:
#   docker build -f deploy/api.Dockerfile -t paczka-api:0.2 .
# Only the listed folders reach the build (deploy/api.Dockerfile.dockerignore).
# Runs as a non-root user on port 8080; keeps no files (state is in SQL Server), so the root file system can be read-only.
#
# Settings at run time (environment; "__" = ":"):
#   ConnectionStrings__Paczka                          – SQL Server (SQL login; never in the image)
#   OpenApi__Enabled=true                                   – /openapi/v1.json + /scalar page
#   Cors__AllowedOrigins__0                                 – only when a browser app calls the API from another host

# ---- build: restore first (cached while no project file changes), then publish ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src/src/paczka
COPY src/paczka/global.json src/paczka/Directory.Build.props src/paczka/Directory.Packages.props ./
COPY src/paczka/Paczka.Contracts/Paczka.Contracts.csproj Paczka.Contracts/
COPY src/paczka/Paczka.Services/Paczka.Services.csproj Paczka.Services/
COPY src/paczka/Paczka.Api/Paczka.Api.csproj Paczka.Api/
RUN dotnet restore Paczka.Api/Paczka.Api.csproj

COPY src/paczka/Paczka.Contracts/ Paczka.Contracts/
COPY src/paczka/Paczka.Services/ Paczka.Services/
COPY src/paczka/Paczka.Api/ Paczka.Api/
RUN dotnet publish Paczka.Api/Paczka.Api.csproj -c Release -o /app --no-restore -p:UseAppHost=false

# ---- runtime: ASP.NET Core only (no SDK); the default image includes ICU (Polish collation of city names) ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Paczka.Api.dll"]
