# syntax=docker/dockerfile:1
# Image of the Angular SPA, served by nginx; nginx also passes /api/ to the REST API,
# so the browser talks to one host only (the SPA calls the relative /api/v1 – no CORS).
# Build context = the Angular workspace. From the repo root:
#   docker build -f deploy/angular.Dockerfile -t paczka:0.1 src/paczka-angular
# Run: API_UPSTREAM = base address of the API (default http://paczka-api – the K8s Service name):
#   docker run -p 8081:8080 -e API_UPSTREAM=http://host.docker.internal:5080 paczka:0.1
# Non-root nginx on port 8080.

# ---- build: npm ci first (cached while package files do not change), then the production build ----
FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npx ng build --configuration production

# ---- runtime: unprivileged nginx (runs as user 101, listens on 8080) ----
FROM nginxinc/nginx-unprivileged:1.28-alpine AS runtime
# the nginx image turns templates/*.template into conf.d/*.conf at start, filling ${API_UPSTREAM}
ENV API_UPSTREAM=http://paczka-api
COPY --from=build /app/dist/paczka/browser /usr/share/nginx/html
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
EXPOSE 8080
