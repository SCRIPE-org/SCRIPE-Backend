using Core.Application.DTOs;
using Core.Application.Messaging;

namespace Entitlements.Application.Queries;

/// <summary>
/// Export subscriptions data as CSV/Excel/PDF with optional filters.
/// </summary>
public sealed record ExportSubscriptionsQuery(
    string Format = "excel",
    string? StatusFilter = null,
    string? TypeFilter = null,
    string? DisplayCurrency = null
) : IQuery<ExportResult>;
