using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Leads.GetEditionsForConversion;

/// <summary>
/// Returns active editions available for lead-to-tenant conversion.
/// Includes pricing details and a flag for contact-sales-only editions
/// (which have no catalog price and always require negotiation).
/// </summary>
public sealed record GetEditionsForConversionQuery : IQuery<Result<List<EditionForConversionResponse>>>;

/// <summary>Response item for each edition available in the conversion wizard.</summary>
/// <summary>
/// Represents the EditionForConversionResponse type.
/// </summary>
public sealed record EditionForConversionResponse(
    /// <summary>Encrypted edition ID.</summary>
    string Id,

    /// <summary>Machine-stable name, e.g. "general-enterprise".</summary>
    string Name,

    /// <summary>User-facing English display name.</summary>
    string DisplayNameEn,

    /// <summary>User-facing Arabic display name.</summary>
    string? DisplayNameAr,

    /// <summary>Edition category key, e.g. "general", "healthcare".</summary>
    string? CategoryKey,

    /// <summary>
    /// True when this edition has no catalog price and requires a negotiated deal.
    /// On the frontend, contact-sales editions skip the "use standard pricing" toggle
    /// and always show the negotiated amount fields.
    /// </summary>
    bool IsContactSalesOnly,

    /// <summary>Standard monthly price in the edition's default currency. Null for contact-sales editions.</summary>
    decimal? MonthlyPrice,

    /// <summary>Standard yearly price. Null for contact-sales editions.</summary>
    decimal? YearlyPrice,

    /// <summary>Default currency code, e.g. "USD".</summary>
    string? DefaultCurrency,

    /// <summary>Number of configurable features in this edition.</summary>
    int FeatureCount,

    /// <summary>Whether this edition is marked as featured/highlighted.</summary>
    bool IsFeatured
);
