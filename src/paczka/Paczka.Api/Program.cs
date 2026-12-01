using System.Text.Json.Serialization;
using Microsoft.AspNetCore.ResponseCompression;
using Paczka.Api.Logging;
using Paczka.Api.Middleware;
using Paczka.Api.RateLimiting;
using Paczka.Api.Rest;
using Paczka.Services;
using Scalar.AspNetCore;
using Serilog;

// bootstrap logger (console) until the host is built: errors while starting are logged too, then the full logger
// (console + Graylog, D31) replaces it. Log.CloseAndFlush sends what is left before the process ends.
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Hosting.Lifetime", Serilog.Events.LogEventLevel.Information)
    .WriteTo.Console(formatProvider: System.Globalization.CultureInfo.InvariantCulture)
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // logging: request lines only, never bodies – no personal data or PDFs in logs (D24);
    // console always, Graylog when Graylog:Address is set (D31)
    builder.Services.AddSerilog((services, log) => log
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .WriteTo.Console(formatProvider: System.Globalization.CultureInfo.InvariantCulture)
        .WriteToGraylog(builder.Configuration, builder.Environment),
        // tests start many app instances in one process, in parallel; the static bootstrap logger can be frozen only once
        preserveStaticLogger: builder.Environment.IsEnvironment("Testing"));

    // provider modules: points, labels (D22, D25); connection string from user-secrets / environment
    builder.Services.AddParcelModules(builder.Configuration);

    // DataAnnotations on the DTOs, run before the endpoint → 400 ValidationProblem with all field errors (D26)
    builder.Services.AddValidation();
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<ApiExceptionHandler>();

    // JSON: camelCase (default), enums as strings ("boxSize": "M"), "" read as null
    builder.Services.ConfigureHttpJsonOptions(o =>
    {
        o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
        o.SerializerOptions.Converters.Add(new EmptyStringAsNullConverter());
    });

    // server "/" = the host the page was opened on; behind the gateway the API sees plain http
    builder.Services.AddOpenApi(o => o.AddDocumentTransformer((document, _, _) =>
    {
        document.Servers = [new() { Url = "/" }];
        return Task.CompletedTask;
    }));

    // CORS: one named policy on /api, origins from config – never AllowAnyOrigin (D26)
    var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    builder.Services.AddCors(o => o.AddPolicy(Program.CorsPolicy, p => p.WithOrigins(origins).AllowAnyHeader().WithMethods("GET", "POST")));

    // the points list is the main load (13 k points) – compress it (D23)
    builder.Services.AddResponseCompression(o =>
    {
        o.EnableForHttps = true;
        o.Providers.Add<BrotliCompressionProvider>();
        o.Providers.Add<GzipCompressionProvider>();
    });

    builder.Services.AddLabelRateLimiting();
    builder.Services.AddHealthChecks();

    var app = builder.Build();

    // one line per request: 5xx / exceptions as Error, /health probes only when they fail
    app.UseSerilogRequestLogging(o => o.GetLevel = RequestLogLevel.Get);
    app.UseExceptionHandler();
    app.UseStatusCodePages();
    app.UseResponseCompression();
    app.UseCors();
    app.UseRateLimiter();                // after CORS: the browser app must be able to read the 429

    if (app.Configuration.GetValue<bool>("OpenApi:Enabled"))
    {
        app.MapOpenApi();                 // /openapi/v1.json
        // /scalar – documentation page (no Swashbuckle, D26), without the buttons that lead to Scalar's own services
        app.MapScalarApiReference(o => o
            .DisableAgent()               // "Ask AI"
            .DisableMcp()                 // "Generate MCP"
            .HideClientButton()           // "Open API Client"
            .HideDeveloperTools()         // toolbar with "Generate SDKs", shown on localhost
            .DisableTelemetry());
    }

    app.MapHealthChecks("/health");      // probes: the process answers, no DB check (D23)
    app.MapApiEndpoints();

    app.Run();
}
// HostAbortedException = WebApplicationFactory / dotnet-ef stop the host on purpose after Build – not an error
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Application failed to start or stopped unexpectedly");
    Environment.ExitCode = 1;
}
finally
{
    Log.CloseAndFlush();
}

/// <summary>Entry point; public for <c>WebApplicationFactory</c> in the tests.</summary>
public partial class Program
{
    public const string CorsPolicy = "Api";
}
