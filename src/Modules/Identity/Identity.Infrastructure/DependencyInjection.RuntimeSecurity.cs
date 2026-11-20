using Core.Application.Abstractions;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Infrastructure;

/// <summary>
/// Registers runtime enforcement services for Personal Access Tokens (<c>scr_pat_...</c>) and
/// global administrator CIDR allowlist evaluation.
/// </summary>
public static partial class DependencyInjection
{
    private static void AddIdentityRuntimeSecurity(this IServiceCollection services)
    {
        services.AddScoped<IPersonalAccessTokenAuthenticator, PersonalAccessTokenAuthenticator>();
        services.AddScoped<IAdminCidrAllowlistEvaluator, AdminCidrAllowlistService>();
    }
}
