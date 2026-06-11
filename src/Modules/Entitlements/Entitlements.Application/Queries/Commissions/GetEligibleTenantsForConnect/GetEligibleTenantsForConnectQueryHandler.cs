using Entitlements.Application.Queries.Commissions.GetEligibleTenantsForConnect;
using Entitlements.Application.Queries.Connect;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;

namespace Entitlements.Application.Queries.Commissions.GetEligibleTenantsForConnect;

/// <summary>
/// Returns tenants eligible for Stripe Connect onboarding.
///
/// Uses Core abstractions (ITenantHierarchyService + ITenantInfoResolver)
/// to avoid a direct dependency on Identity.Domain — correct cross-module pattern.
///
/// "Eligible" = all non-root tenants visible to the caller.
/// The System root is excluded because it uses Stripe directly via API keys,
/// not through a Connect Express account.
/// </summary>
public sealed class GetEligibleTenantsForConnectQueryHandler
    : IRequestHandler<GetEligibleTenantsForConnectQuery, Result<IReadOnlyList<EligibleTenantItem>>>
{
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IIdEncryptionService _idEncryption;

    public GetEligibleTenantsForConnectQueryHandler(
        ITenantInfoResolver tenantInfoResolver,
        IIdEncryptionService idEncryption
    )
    {
        _tenantInfoResolver = tenantInfoResolver;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<EligibleTenantItem>>> Handle(
        GetEligibleTenantsForConnectQuery request,
        CancellationToken ct
    )
    {
        // Fetch all tenants via Core abstraction — this returns all non-system tenants
        var allTenants = await _tenantInfoResolver.SearchAsync(
            request.Search,
            maxResults: 50,
            ct: ct
        );

        var results = allTenants
            .OrderBy(t => t.Name)
            .Select(t => new EligibleTenantItem(
                Id: _idEncryption.Encrypt(t.Id),
                Name: t.Name,
                Code: t.Code
            ))
            .ToList();

        return results;
    }
}
