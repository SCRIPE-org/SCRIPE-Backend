using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace DataTransfer.Application;

/// <summary>
/// DataTransfer Application layer DI registration and AstraFlow assembly marker.
/// Handlers, <c>[AstraGenerateMapping]</c> compile-time mappers (<see cref="Mapping.DataTransferMaps"/>),
/// and FluentValidation <c>AbstractValidator&lt;T&gt;</c> classes in this assembly are auto-discovered
/// when <see cref="DependencyInjection"/> is passed to <c>AddCoreApplication</c> via <c>ModuleRegistration</c>.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds DataTransfer Application services.
    /// </summary>
    public static IServiceCollection AddDataTransferApplication(
        this IServiceCollection services
    )
    {
        return services;
    }

    /// <summary>
    /// Gets the assembly marker for SCRIPE AstraFlow mediator and validator registration.
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
