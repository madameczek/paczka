using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Paczka.Api.RateLimiting;

/// <summary>Section <c>RateLimiting</c>.</summary>
internal sealed class RateLimitSettings
{
    public const string Section = "RateLimiting";

    /// <summary>Labels one client may create per window.</summary>
    [Range(1, int.MaxValue)]
    public int PermitLimit { get; init; } = 10;

    [Range(1, 86_400)]
    public int WindowSeconds { get; init; } = 60;

    /// <summary>
    /// Request header with the client's address, set by the proxy in front (e.g. a CDN), which must overwrite it.
    /// Empty, missing or not an IP address: the address of the connection, i.e. behind a proxy all clients share one limit.
    /// </summary>
    public string ClientIpHeader { get; init; } = "";
}

/// <summary>Fixed window per client address for creating labels; over the limit → 429 <c>ProblemDetails</c> + <c>Retry-After</c>.</summary>
internal static class RateLimitingSetup
{
    public const string CreateLabelPolicy = "create-label";
    public const string RateLimitedCode = "RATE_LIMITED";

    public static IServiceCollection AddLabelRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitSettings>()
            .BindConfiguration(RateLimitSettings.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services.AddRateLimiter(o =>
        {
            o.AddPolicy(CreateLabelPolicy, http =>
            {
                var settings = http.RequestServices.GetRequiredService<IOptions<RateLimitSettings>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(ClientIp(http, settings.ClientIpHeader), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.PermitLimit,
                    Window = TimeSpan.FromSeconds(settings.WindowSeconds),
                    QueueLimit = 0,
                });
            });
            o.OnRejected = async (context, _) =>
            {
                var http = context.HttpContext;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    http.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await http.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many requests.",
                        Detail = "Try again later.",
                        Extensions = { ["code"] = RateLimitedCode },
                    },
                });
            };
        });
    }

    private static string ClientIp(HttpContext http, string header)
    {
        // a valid address only: with any text as the key, a client could get a fresh limit for every request
        if (header.Length > 0 && IPAddress.TryParse(http.Request.Headers[header].ToString().Trim(), out var ip))
        {
            return ip.ToString();
        }
        return http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
