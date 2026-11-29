using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Queries.Commissions.GetCurrentTenantTransactions;
using Entitlements.Application.Queries.Connect;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetCurrentTenantTransactions;

/// <summary>
/// Returns the current tenant's own transactions with a financial summary.
/// JWT-scoped — no admin escalation needed.
/// Industry-standard merchant dashboard data:
///   - Financial summary (gross, fees, net, refunds)
///   - Paginated transaction list with type/status tagging
///   - Supports filtering by status, type, and date range
/// </summary>
public sealed class GetCurrentTenantTransactionsQueryHandler
    : IRequestHandler<GetCurrentTenantTransactionsQuery, Result<TenantTransactionsResponse>>
{
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _localizer;

    public GetCurrentTenantTransactionsQueryHandler(
        IPlatformCommissionRepository commissionRepo,
        ITenantStripeAccountRepository accountRepo,
        IIdEncryptionService enc,
        ILocalizer localizer
    )
    {
        _commissionRepo = commissionRepo;
        _accountRepo = accountRepo;
        _enc = enc;
        _localizer = localizer;
    }

    public async Task<Result<TenantTransactionsResponse>> Handle(
        GetCurrentTenantTransactionsQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        var account = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (account == null)
            return Error.NotFound(_localizer["stripeConnect.accountNotFound"]);

        // ── Pagination guards ──
        var page = Math.Max(request.Page, 1);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        // ── Parse filters ──
        CommissionStatus? statusFilter = null;
        if (
            !string.IsNullOrEmpty(request.Status)
            && Enum.TryParse<CommissionStatus>(request.Status, true, out var parsed)
        )
        {
            statusFilter = parsed;
        }

        // ── Date range guard: max 1 year ──
        if (
            request.FromDate.HasValue
            && request.ToDate.HasValue
            && (request.ToDate.Value - request.FromDate.Value).TotalDays > 366
        )
        {
            return Error.Validation(_localizer["stripeConnect.dateRangeTooLarge"]);
        }

        // ── Fetch paginated commissions ──
        var (items, totalCount) = await _commissionRepo.GetByTenantIdPagedAsync(
            tenantId,
            page,
            pageSize,
            statusFilter,
            request.FromDate,
            request.ToDate,
            ct
        );

        // ── Fetch aggregate stats ──
        var (totalCommission, totalRefunded, totalTransactionCount) =
            await _commissionRepo.GetTenantStatsAsync(tenantId, ct);

        var currency = account.DefaultCurrency?.ToLowerInvariant() ?? "usd";

        // ── Compute financial summary ──
        // GrossRevenue = sum of all gross (before platform fee)
        // PlatformFees = sum of all commission amounts
        // NetRevenue   = what the tenant received
        var totalGross =
            items.Count > 0
                ? (
                    await _commissionRepo.GetByTenantIdPagedAsync(
                        tenantId,
                        1,
                        int.MaxValue,
                        null,
                        null,
                        null,
                        ct
                    )
                ).Items.Sum(c => c.GrossAmount)
                : 0m;
        var totalFees =
            items.Count > 0
                ? (
                    await _commissionRepo.GetByTenantIdPagedAsync(
                        tenantId,
                        1,
                        int.MaxValue,
                        null,
                        null,
                        null,
                        ct
                    )
                ).Items.Sum(c => c.CommissionAmount)
                : 0m;
        var totalNet = totalGross - totalFees;
        var refundCount =
            items.Count > 0
                ? (
                    await _commissionRepo.GetByTenantIdPagedAsync(
                        tenantId,
                        1,
                        int.MaxValue,
                        null,
                        null,
                        null,
                        ct
                    )
                ).Items.Count(c =>
                    c.Status == CommissionStatus.Refunded
                    || c.Status == CommissionStatus.PartiallyRefunded
                )
                : 0;

        var summary = new TenantFinancialSummary(
            TotalGrossRevenue: totalGross,
            TotalPlatformFees: totalFees,
            TotalNetRevenue: totalNet,
            TotalRefunded: totalRefunded,
            TotalTransactions: totalTransactionCount,
            RefundCount: refundCount,
            Currency: currency
        );

        // ── Map transactions ──
        var transactions = items
            .Select(c => new TenantTransactionItem(
                Id: _enc.Encrypt(c.Id),
                Type: DeriveTransactionType(c),
                Status: c.Status.ToString(),
                GrossAmount: c.GrossAmount,
                PlatformFee: c.CommissionAmount,
                NetAmount: c.NetAmount,
                Currency: c.Currency,
                CommissionRate: c.CommissionRate,
                StripePaymentIntentId: c.StripePaymentIntentId,
                RefundedAmount: c.RefundedAmount,
                RefundedAt: c.RefundedAt,
                TransactionDate: c.CollectedAt ?? c.CreatedAt
            ))
            .ToList();

        var pagedResult = new PagedResult<TenantTransactionItem>(
            transactions,
            totalCount,
            page,
            pageSize
        );

        return new TenantTransactionsResponse(summary, pagedResult);
    }

    /// <summary>
    /// Derives a user-friendly transaction type from the commission status.
    /// </summary>
    private static string DeriveTransactionType(PlatformCommission c) =>
        c.Status switch
        {
            CommissionStatus.Refunded => "Refund",
            CommissionStatus.PartiallyRefunded => "PartialRefund",
            _ => "Payment",
        };
}
