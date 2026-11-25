using Core.Application.Abstractions.Compliance;
using Identity.Infrastructure.Compliance;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Infrastructure;

public static partial class DependencyInjection
{
    /// <summary>
    /// Registers Identity compliance ownership verification services without colliding
    /// with general services/jobs DI registration.
    /// </summary>
    private static void AddIdentityComplianceServices(this IServiceCollection services)
    {
        services.AddScoped<IDsrSubjectOwnershipVerifier, IdentityDsrSubjectOwnershipVerifier>();
    }
}
