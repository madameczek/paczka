using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Paczka.Blazor;
using Paczka.Blazor.Core;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");   // <PageTitle>

// production: the API is on the same origin (nginx); development: appsettings.Development.json
var api = new Uri(builder.Configuration["ApiBaseUrl"] ?? $"{builder.HostEnvironment.BaseAddress}api/v1/");
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = api });
builder.Services.AddScoped<ParcelApi>();
builder.Services.AddScoped<I18n>();

var app = builder.Build();
app.Services.GetRequiredService<I18n>().Load();
await app.RunAsync();
