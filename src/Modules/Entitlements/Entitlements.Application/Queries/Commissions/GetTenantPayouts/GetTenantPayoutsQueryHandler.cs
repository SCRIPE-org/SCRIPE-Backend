using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Queries.Commissions.GetTenantPayouts;
using Entitlements.Application.Queries.Connect;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetTenantPayouts;

/// <summary>
/// Returns payout history and recent commissions for a specific tenant.
/// Reads from TenantStripeAccount (lifetime stats) + PlatformCommission (recent records).
/// </summary>
public sealed class GetTenantPayoutsQueryHandler
    : IRequestHandler<GetTenantPayoutsQuery, Result<PayoutHistoryResponse>>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;

    public GetTenantPayoutsQueryHandler(
        ITenantStripeAccountRepository accountRepo,
        IPlatformCommissionRepository commissionRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _accountRepo = accountRepo;
        _commissionRepo = commissionRepo;
        _idEncryption = idEncryption;
        _localizer = localizer;
    }

    public async Task<Result<PayoutHistoryResponse>> Handle(
        GetTenantPayoutsQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        var account = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (account == null)
            return Error.NotFound(_localizer["stripeConnect.accountNotFound"]);

        // Cap at 20 for payout history (dense data, no need for 100 rows)
        var pageSize = Math.Clamp(request.PageSize, 1, 20);

        var (commissions, _) = await _commissionRepo.GetByTenantIdPagedAsync(
            tenantId,
            request.Page,
            pageSize,
            null, // status filter
            null, // fromDate
            null, // toDate
            ct
        );

        var recentCommissions = commissions.Select(c => MapToResponse(c)).ToList();

        return new PayoutHistoryResponse(
            TenantId: _idEncryption.Encrypt(tenantId),
            TotalPayoutsAmount: account.TotalPayoutsAmount,
            TotalPayoutsCount: account.TotalPayoutsCount,
            LastPayoutAt: account.LastPayoutAt,
            RecentCommissions: recentCommissions
        );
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
