using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Exceptions;
using Entitlements.Application.Queries.Commissions.GetTopTenants;
using Entitlements.Application.Queries.Connect;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetTopTenants;

/// <summary>
/// Returns top revenue-generating tenants.
/// </summary>
public sealed class GetTopTenantsQueryHandler
    : IRequestHandler<GetTopTenantsQuery, Result<IReadOnlyList<TopTenantResponse>>>
{
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetTopTenantsQueryHandler(
        IPlatformCommissionRepository commissionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _commissionRepo = commissionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<TopTenantResponse>>> Handle(
        GetTopTenantsQuery request,
        CancellationToken ct
    )
    {
        var topTenants = await _commissionRepo.GetTopTenantsAsync(
            request.Top,
            request.FromDate,
            ct
        );

        var result = topTenants
            .Select(t => new TopTenantResponse(
                TenantId: _idEncryption.Encrypt(t.TenantId),
                TotalCommission: t.TotalCommission,
                TransactionCount: t.TransactionCount
            ))
            .ToList();

        return result;
    }
}
