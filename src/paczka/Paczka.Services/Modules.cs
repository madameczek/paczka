using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Paczka.Services.Labels.Core;
using Paczka.Services.Labels.Infrastructure;
using Paczka.Services.Points.Core;
using Paczka.Services.Points.Infrastructure;
using Paczka.Services.Shared.Core;
using Paczka.Services.Shared.Infrastructure;

namespace Paczka.Services;

/// <summary>Module registration (src/paczka/CLAUDE.md: Add[Module]Module).</summary>
public static class Modules
{
    /// <summary>All provider modules: points, labels.</summary>
    public static IServiceCollection AddParcelModules(this IServiceCollection services, IConfiguration configuration) =>
        services.AddPointsModule(configuration).AddLabelsModule(configuration);

    public static IServiceCollection AddPointsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddShared(configuration);
        services.TryAddSingleton<IPointsStore, DapperPointsStore>();
        services.TryAddSingleton<PointsCatalog>();
        return services;
    }

    public static IServiceCollection AddLabelsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddShared(configuration);
        services.TryAddSingleton<IParcelStore, DapperParcelStore>();
        services.TryAddSingleton<ILabelPdfRenderer, PdfLabelRenderer>();
        services.AddValidatorsFromAssemblyContaining<CreateLabelValidator>(ServiceLifetime.Singleton, includeInternalTypes: true);
        return services;
    }

    private static void AddShared(this IServiceCollection services, IConfiguration configuration)
    {
        if (services.Any(d => d.ServiceType == typeof(SqlConnectionFactory)))
        {
            return; // already added by another module
        }
        services.AddOptions<DatabaseOptions>()
            .Configure(o => o.ConnectionString = configuration.GetConnectionString("Paczka"))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.TryAddSingleton<SqlConnectionFactory>();
        // memory only (D23); Redis = config-only addition later. The points list is over the default limit of 1 MB
        services.AddHybridCache(o => o.MaximumPayloadBytes = 10 * 1024 * 1024);
        // handlers are injected by their concrete type (no mediator, D22)
        foreach (var handler in typeof(Modules).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IHandler).IsAssignableFrom(t)))
        {
            services.TryAddScoped(handler);
        }
    }
}
