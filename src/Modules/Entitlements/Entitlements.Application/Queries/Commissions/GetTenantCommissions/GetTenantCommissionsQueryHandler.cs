using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Queries.Commissions.GetTenantCommissions;
using Entitlements.Application.Queries.Connect;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetTenantCommissions;

/// <summary>
/// Returns paginated commissions for a specific tenant.
/// </summary>
public sealed class GetTenantCommissionsQueryHandler
    : IRequestHandler<GetTenantCommissionsQuery, Result<PagedResult<CommissionResponse>>>
{
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;

    public GetTenantCommissionsQueryHandler(
        IPlatformCommissionRepository commissionRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _commissionRepo = commissionRepo;
        _idEncryption = idEncryption;
        _localizer = localizer;
    }

    public async Task<Result<PagedResult<CommissionResponse>>> Handle(
        GetTenantCommissionsQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        var pageSize = Math.Min(request.PageSize, 100);

        CommissionStatus? statusFilter = null;
        if (
            !string.IsNullOrEmpty(request.Status)
            && Enum.TryParse<CommissionStatus>(request.Status, true, out var parsed)
        )
        {
            statusFilter = parsed;
        }

        var (items, totalCount) = await _commissionRepo.GetByTenantIdPagedAsync(
            tenantId,
            request.Page,
            pageSize,
            statusFilter,
            request.FromDate,
            request.ToDate,
            ct
        );

        var responses = items.Select(MapToResponse).ToList();
        return new PagedResult<CommissionResponse>(responses, totalCount, request.Page, pageSize);
    }

    private CommissionResponse MapToResponse(PlatformCommission c) =>
        new(
            Id: _idEncryption.Encrypt(c.Id),
            TenantId: _idEncryption.Encrypt(c.TenantId),
            CustomerAccountSubscriptionId: c.CustomerAccountSubscriptionId.HasValue
                ? _idEncryption.Encrypt(c.CustomerAccountSubscriptionId.Value)
                : null,
            StripePaymentIntentId: c.StripePaymentIntentId,
            GrossAmount: c.GrossAmount,
            CommissionAmount: c.CommissionAmount,
            CommissionRate: c.CommissionRate,
            NetAmount: c.NetAmount,
            Currency: c.Currency,
            Status: c.Status.ToString(),
            CollectedAt: c.CollectedAt,
            RefundedAt: c.RefundedAt,
            RefundedAmount: c.RefundedAmount,
            CreatedAt: c.CreatedAt
        );
}
