using Core.Application.Idempotency;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Core.Infrastructure.Database;

/// <summary>
/// Service registration extensions for module durable idempotency receipt contexts.
/// </summary>
public static class ModuleReceiptContextExtensions
{
    /// <summary>
    /// Registers a module's <see cref="DbContext"/> as the durable receipt persistence context for that module.
    /// Enables atomic 3-transaction idempotency protocol within the module's database boundary.
    /// </summary>
    public static IServiceCollection AddModuleReceiptContext<TContext>(
        this IServiceCollection services,
        string moduleName
    )
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);

        // Register registry and resolver infrastructure
        services.TryAddSingleton<ModuleReceiptContextRegistry>();
        services.TryAddScoped<IModuleDbContextResolver, ModuleDbContextResolver>();

        // Register module receipt registration record
        services.AddSingleton(new ModuleReceiptRegistration(moduleName, typeof(TContext)));

        return services;
    }
}
