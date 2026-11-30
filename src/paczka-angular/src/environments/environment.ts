// Production build (served next to the API, e.g. nginx in docker-compose, D21): the API is on the same origin.
export const environment = {
  production: true,
  apiBaseUrl: '/api/v1',
};
