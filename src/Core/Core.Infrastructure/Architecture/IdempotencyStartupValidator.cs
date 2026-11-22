using System.Reflection;
using Core.Application.Idempotency;
using Core.Infrastructure.Database;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Architecture;

/// <summary>
/// Fail-fast startup hosted service that validates that every module assembly
/// containing <see cref="IIdempotentCommand"/> implementations has registered
/// its durable receipt persistence context via <c>services.AddModuleReceiptContext&lt;TContext&gt;(moduleName)</c>.
/// Throws an <see cref="InvalidOperationException"/> immediately on application startup if any module omits registration.
/// </summary>
public sealed class IdempotencyStartupValidator : IHostedService
{
    private readonly ModuleReceiptContextRegistry _registry;
    private readonly ILogger<IdempotencyStartupValidator>? _logger;

    public IdempotencyStartupValidator(
        ModuleReceiptContextRegistry registry,
        ILogger<IdempotencyStartupValidator>? logger = null
    )
    {
        _registry = registry;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        ValidateAllIdempotentModulesRegistered();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>
    /// Scans candidate assemblies and validates that each module with IIdempotentCommand has a registered receipt context.
    /// Accessible for unit and governance testing.
    /// </summary>
    public void ValidateAllIdempotentModulesRegistered()
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        ValidateAssemblies(assemblies);
    }

    /// <summary>
    /// Validates a specific collection of assemblies against the registered receipt contexts.
    /// </summary>
    public void ValidateAssemblies(IEnumerable<Assembly> assemblies)
    {
        var modulesWithIdempotentCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var assembly in assemblies)
        {
            if (assembly.IsDynamic)
                continue;

            var asmName = assembly.GetName().Name ?? string.Empty;
            // Only inspect SCRIPE Application or Domain assemblies
            if (
                !asmName.EndsWith(".Application", StringComparison.OrdinalIgnoreCase)
                && !asmName.Contains("Core.Application", StringComparison.OrdinalIgnoreCase)
            )
            {
                continue;
            }

            Type[] types;
            try
            {
                types = assembly.GetExportedTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).Select(t => t!).ToArray();
            }
            catch
            {
                continue;
            }

            foreach (var type in types)
            {
                if (type.IsAbstract || type.IsInterface)
                    continue;

                if (typeof(IIdempotentCommand).IsAssignableFrom(type))
                {
                    // Infer module name from assembly (e.g. "Identity.Application" -> "Identity")
                    var inferredModule = asmName.Split('.')[0];
                    if (!string.IsNullOrEmpty(inferredModule))
                    {
                        // CRM and Venue retain their custom receipt stores
                        if (
                            string.Equals(inferredModule, "CRM", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(
                                inferredModule,
                                "Venue",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            continue;
                        }

                        modulesWithIdempotentCommands.Add(inferredModule);
                    }
                }
            }
        }

        var missingModules = new List<string>();
        foreach (var module in modulesWithIdempotentCommands)
        {
            if (!_registry.TryGetContextType(module, out _))
            {
                missingModules.Add(module);
            }
        }

        if (missingModules.Count > 0)
        {
            var missingList = string.Join(", ", missingModules);
            _logger?.LogCritical(
                "FATAL: The following modules declare IIdempotentCommand implementations but have not registered a receipt DbContext: {MissingModules}",
                missingList
            );
            throw new InvalidOperationException(
                $"FATAL: Module(s) '{missingList}' declare commands implementing IIdempotentCommand but have not registered a receipt DbContext via services.AddModuleReceiptContext<TContext>()."
            );
        }

        _logger?.LogInformation(
            "IdempotencyStartupValidator successfully verified all {Count} idempotent modules have registered durable receipt stores.",
            modulesWithIdempotentCommands.Count
        );
    }
}
