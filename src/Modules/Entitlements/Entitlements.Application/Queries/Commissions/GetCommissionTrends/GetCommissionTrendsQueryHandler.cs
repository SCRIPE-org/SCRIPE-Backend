using Entitlements.Application.Queries.Commissions.GetCommissionTrends;
using Entitlements.Application.Queries.Connect;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Exceptions;

using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetCommissionTrends;

/// <summary>
/// Returns commission trend data points for charting.
/// </summary>
public sealed class GetCommissionTrendsQueryHandler
    : IRequestHandler<GetCommissionTrendsQuery, Result<IReadOnlyList<CommissionTrendPoint>>>
{
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;

    public GetCommissionTrendsQueryHandler(
        IPlatformCommissionRepository commissionRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _commissionRepo = commissionRepo;
        _idEncryption = idEncryption;
        _localizer = localizer;
    }

    public async Task<Result<IReadOnlyList<CommissionTrendPoint>>> Handle(
        GetCommissionTrendsQuery request,
        CancellationToken ct
    )
    {
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.Decrypt(request.TenantId);
            if (tenantId == Guid.Empty)
                return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);
        }

        var trends = await _commissionRepo.GetDailyTrendsAsync(request.Days, tenantId, ct);
        var result = trends.Select(t => new CommissionTrendPoint(t.Date, t.Amount, t.Count))
            .ToList();

        return result;
    }
}
