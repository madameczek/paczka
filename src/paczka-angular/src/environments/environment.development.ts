// `ng serve` (http://localhost:4200) → the REST API run locally (`dotnet run --project Paczka.Api`).
// The API allows this origin in its CORS policy (Cors:AllowedOrigins, D26).
export const environment = {
  production: false,
  apiBaseUrl: 'http://localhost:5080/api/v1',
};
