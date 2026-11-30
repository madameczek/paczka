using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Paczka.Api.Middleware;

/// <summary>
/// Infrastructure failures → <c>ProblemDetails</c> without stack traces (D26): database unreachable → 503,
/// anything else → 500 (default handler). Business errors never get here – they are <c>Result</c> values.
/// </summary>
internal sealed partial class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    // connection / login / timeout errors: the database is down or unreachable, not a bug in the request
    // (11001 = server name not found in DNS – seen on k3s when one of the node's DNS servers does not know the LAN name)
    private static readonly HashSet<int> Unavailable = [-2, 2, 53, 233, 4060, 10053, 10054, 10060, 11001, 18456, 40613];

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // the client went away: SqlClient reports a cancelled command as SqlException, not OperationCanceledException
        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            LogCancelled(httpContext.Request.Path.Value);
            return true;
        }
        if (exception is not SqlException sql || !(Unavailable.Contains(sql.Number) || sql.InnerException is TimeoutException))
        {
            return false;
        }
        LogDatabaseUnavailable(exception, sql.Number);
        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "The database is unavailable.",
                Detail = "Try again later.",
            },
        });
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Request {Path} cancelled by the client")]
    private partial void LogCancelled(string? path);

    [LoggerMessage(Level = LogLevel.Error, Message = "Database unavailable (SQL error {Number})")]
    private partial void LogDatabaseUnavailable(Exception ex, int number);
}
