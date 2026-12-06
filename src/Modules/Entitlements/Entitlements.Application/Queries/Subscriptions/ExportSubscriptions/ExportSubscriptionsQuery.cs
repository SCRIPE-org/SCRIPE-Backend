using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;

/// <summary>
/// Export subscriptions data as CSV/Excel/PDF with comprehensive filters.
/// </summary>
public sealed record ExportSubscriptionsQuery(
    string Format = "excel",
    string? StatusFilter = null,
    string? TypeFilter = null,
    string? DisplayCurrency = null,
    // ── Date range filters ─────────────────────────
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    // ── Expiring soon (subscriptions ending within N days) ──
    int? ExpiringInDays = null,
    // ── Edition filter ─────────────────────────────
    string? EditionFilter = null
) : IQuery<Result<ExportResult>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.view";
}
