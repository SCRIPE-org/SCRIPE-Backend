using Core.Application.Abstractions.Crm;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Infrastructure;

/// <summary>
/// Registers Identity cross-module contracts consumed by CRM.
/// </summary>
public static partial class DependencyInjection
{
    private static void AddIdentityCrmIntegrations(IServiceCollection services)
    {
        services.AddScoped<ICrmTenantUserLookupReader, CrmTenantUserLookupReader>();
    }
}
