using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Commissions.GetCommissionLedgers;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetCommissionLedgers;

/// <summary>
/// Unified commission ledger query.
///
/// Merges two separate commission storage systems into one paginated view:
///   1. PlatformCommission   — Stripe Connect (application_fee_amount, instant collection)
///   2. CommissionLedgerEntry — PayPal / Paymob (post-billing, monthly invoicing)
///
/// Both sources are queried in parallel, normalised to CommissionLedgerResponse,
/// merged, sorted by CreatedAt descending, then paginated in memory.
/// </summary>
public sealed class GetCommissionLedgersQueryHandler
    : IRequestHandler<GetCommissionLedgersQuery, Result<PagedResult<CommissionLedgerResponse>>>
{
    private readonly ICommissionLedgerRepository _ledgerRepo;
    private readonly IPlatformCommissionRepository _platformRepo;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly ICurrentUser? _currentUser;

    public GetCommissionLedgersQueryHandler(
        ICommissionLedgerRepository ledgerRepo,
        IPlatformCommissionRepository platformRepo,
        IIdEncryptionService? idEncryption = null,
        IPermissionChecker? permissionChecker = null,
        ICurrentUser? currentUser = null
    )
    {
        _ledgerRepo = ledgerRepo;
        _platformRepo = platformRepo;
        _idEncryption = idEncryption;
        _permissionChecker = permissionChecker;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<CommissionLedgerResponse>>> Handle(
        GetCommissionLedgersQuery request,
        CancellationToken ct
    )
    {
        var scopedTenant = await EntitlementsTenantAccessGuard.ResolveScopedTenantIdAsync(
            request.TenantId,
            _idEncryption,
            _permissionChecker,
            _currentUser,
            forceCallerTenantWhenOmitted: true,
            ct
        );
        if (scopedTenant.IsFailure)
            return scopedTenant.Error;

        var tenantId = scopedTenant.Value;
        CommissionLedgerStatus? ledgerStatus = Enum.TryParse<CommissionLedgerStatus>(
            request.Status,
            true,
            out var ps
        )
            ? ps
            : null;

        // ── Determine which sources to query based on optional Gateway filter ──────

        bool includeConnect =
            request.Gateway is null || request.Gateway == PaymentGatewayType.StripeConnect;

        bool includePostBilling =
            request.Gateway is null
            || request.Gateway is PaymentGatewayType.PayPal or PaymentGatewayType.Paymob;

        // ── Fetch from both sources in parallel ─────────────────────────────────────

        var connectTask = includeConnect
            ? FetchPlatformCommissionsAsync(tenantId, request.FromDate, request.ToDate, ct)
            : Task.FromResult<IReadOnlyList<CommissionLedgerResponse>>(
                Array.Empty<CommissionLedgerResponse>()
            );

        var postBillingTask = includePostBilling
            ? FetchLedgerEntriesAsync(
                tenantId,
                ledgerStatus,
                request.Gateway,
                request.FromDate,
                request.ToDate,
                ct
            )
            : Task.FromResult<IReadOnlyList<CommissionLedgerResponse>>(
                Array.Empty<CommissionLedgerResponse>()
            );

        await Task.WhenAll(connectTask, postBillingTask);

        // ── Merge, sort by newest first, then paginate ──────────────────────────────

        var allItems = connectTask
            .Result.Concat(postBillingTask.Result)
            .OrderByDescending(x => x.CreatedAt)
            .ToList();

        var totalCount = allItems.Count;
        var paged = allItems
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        return Result.Success(
            new PagedResult<CommissionLedgerResponse>(
                paged,
                totalCount,
                request.Page,
                request.PageSize
            )
        );
    }

    // ── Stripe Connect: PlatformCommission → CommissionLedgerResponse ────────────

    private async Task<IReadOnlyList<CommissionLedgerResponse>> FetchPlatformCommissionsAsync(
        Guid? tenantId,
        DateTime? from,
        DateTime? to,
        CancellationToken ct
    )
    {
        // Fetch a large page — merging happens in memory after both queries
        // For platform scale (thousands of tenants), a DB-level UNION view would be more efficient,
        // but this is correct and simple for current scale.
        const int MaxFetch = 10_000;

        (IReadOnlyList<PlatformCommission> items, int _) = tenantId.HasValue
            ? await _platformRepo.GetByTenantIdPagedAsync(
                tenantId.Value,
                1,
                MaxFetch,
                null,
                from,
                to,
                ct
            )
            : await _platformRepo.GetAllPagedAsync(1, MaxFetch, null, from, to, ct);

        return items
            .Select(c => new CommissionLedgerResponse(
                Id: c.Id,
                TenantId: c.TenantId,
                CustomerAccountSubscriptionId: c.CustomerAccountSubscriptionId,
                PaymentTransactionId: null, // PlatformCommission uses StripePaymentIntentId instead
                CommissionInvoiceId: null, // Instant collection — never invoiced
                Gateway: PaymentGatewayType.StripeConnect,
                GatewayTransactionId: c.StripePaymentIntentId,
                GrossAmount: c.GrossAmount,
                CommissionRate: c.CommissionRate,
                CommissionAmount: c.CommissionAmount,
                NetAmount: c.NetAmount,
                Currency: NormalizeCurrency(c.Currency),
                Status: c.Status.ToString(),
                CollectionMethod: "Instant",
                StripePaymentIntentId: c.StripePaymentIntentId,
                Notes: null,
                CreatedAt: c.CreatedAt,
                UpdatedAt: c.ModifiedAt
            ))
            .ToList();
    }

    // ── PayPal / Paymob: CommissionLedgerEntry → CommissionLedgerResponse ────────

    private async Task<IReadOnlyList<CommissionLedgerResponse>> FetchLedgerEntriesAsync(
        Guid? tenantId,
        CommissionLedgerStatus? status,
        PaymentGatewayType? gateway,
        DateTime? from,
        DateTime? to,
        CancellationToken ct
    )
    {
        const int MaxFetch = 10_000;

        var (items, _) = await _ledgerRepo.GetPagedAsync(
            tenantId,
            status,
            gateway,
            from,
            to,
            1,
            MaxFetch,
            ct
        );

        return items
            .Select(x => new CommissionLedgerResponse(
                Id: x.Id,
                TenantId: x.TenantId,
                CustomerAccountSubscriptionId: x.CustomerAccountSubscriptionId,
                PaymentTransactionId: x.PaymentTransactionId,
                CommissionInvoiceId: x.CommissionInvoiceId,
                Gateway: x.Gateway,
                GatewayTransactionId: x.GatewayTransactionId,
                GrossAmount: x.GrossAmount,
                CommissionRate: x.CommissionRate,
                CommissionAmount: x.CommissionAmount,
                NetAmount: x.GrossAmount - x.CommissionAmount,
                Currency: x.Currency.ToString(),
                Status: x.Status.ToString(),
                CollectionMethod: "PostBilling",
                StripePaymentIntentId: null,
                Notes: x.Notes,
                CreatedAt: x.CreatedAt,
                UpdatedAt: x.ModifiedAt
            ))
            .ToList();
    }

    // ── Helpers ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Normalises PlatformCommission.Currency (stored as lowercase ISO string, e.g. "usd")
    /// to the same string format used by CommissionLedgerEntry.Currency.ToString().
    /// Best practice: return the uppercase ISO code so the frontend can display it uniformly.
    /// </summary>
    private static string NormalizeCurrency(string rawCurrency)
    {
        if (string.IsNullOrWhiteSpace(rawCurrency))
            return "USD";
        // Try enum parse first (covers "Usd", "USD", "usd")
        if (Enum.TryParse<Currency>(rawCurrency, ignoreCase: true, out var parsed))
            return parsed.ToString();
        // Fallback: uppercase the raw string (handles non-enum currencies like "eur", "gbp")
        return rawCurrency.ToUpperInvariant();
    }
}
