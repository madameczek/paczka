using System.ComponentModel.DataAnnotations;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace Paczka.Services.Shared.Infrastructure;

/// <summary>
/// Connection string <c>ConnectionStrings:Paczka</c> from user-secrets / environment
/// (<c>ConnectionStrings__Paczka</c>), never from appsettings (D16). Validated at start-up: a pod without it
/// fails to start instead of passing the process probe and failing every request.
/// </summary>
public sealed class DatabaseOptions
{
    [Required(ErrorMessage = "ConnectionStrings:Paczka is not set (user-secrets / environment ConnectionStrings__Paczka).")]
    public string? ConnectionString { get; set; }
}

/// <summary>Opens connections to the project database.</summary>
internal sealed class SqlConnectionFactory(IOptions<DatabaseOptions> options)
{
    public async Task<SqlConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqlConnection(options.Value.ConnectionString);
        try
        {
            await connection.OpenAsync(ct).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
