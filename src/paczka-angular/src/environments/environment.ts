// Production build (served next to the API, e.g. nginx in deploy/): the API is on the same origin.
export const environment = {
  production: true,
  apiBaseUrl: '/api/v1',
};
