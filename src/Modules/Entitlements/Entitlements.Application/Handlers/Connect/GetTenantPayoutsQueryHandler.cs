using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.Queries;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Handlers.Connect;

/// <summary>
/// Returns payout history and recent commissions for a specific tenant.
/// Reads from TenantStripeAccount (lifetime stats) + PlatformCommission (recent records).
/// </summary>
public sealed class GetTenantPayoutsQueryHandler
    : IQueryHandler<GetTenantPayoutsQuery, PayoutHistoryResponse>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetTenantPayoutsQueryHandler(
        ITenantStripeAccountRepository accountRepo,
        IPlatformCommissionRepository commissionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _accountRepo = accountRepo;
        _commissionRepo = commissionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PayoutHistoryResponse>> Handle(
        GetTenantPayoutsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.Validation("Invalid tenant ID.");

        var account = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (account == null)
            return Error.NotFound("No Stripe Connect account found for this tenant.");

        // Cap at 20 for payout history (dense data, no need for 100 rows)
        var pageSize = Math.Clamp(request.PageSize, 1, 20);

        var (commissions, _) = await _commissionRepo.GetByTenantIdPagedAsync(
            tenantId,
            request.Page,
            pageSize,
            null,   // status filter
            null,   // fromDate
            null,   // toDate
            ct
        );

        var recentCommissions = commissions
            .Select(c => MapToResponse(c))
            .ToList();

        return new PayoutHistoryResponse(
            TenantId: _idEncryption.Encrypt(tenantId),
            TotalPayoutsAmount: account.TotalPayoutsAmount,
            TotalPayoutsCount: account.TotalPayoutsCount,
            LastPayoutAt: account.LastPayoutAt,
            RecentCommissions: recentCommissions
        );
    }

    private CommissionResponse MapToResponse(PlatformCommission c) => new(
        Id: _idEncryption.Encrypt(c.Id),
        TenantId: _idEncryption.Encrypt(c.TenantId),
        UserSubscriptionId: _idEncryption.Encrypt(c.UserSubscriptionId),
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
