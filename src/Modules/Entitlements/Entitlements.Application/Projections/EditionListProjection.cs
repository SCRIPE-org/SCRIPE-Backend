using System.Linq.Expressions;
using AstraFlow.Mapper;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;

namespace Entitlements.Application.Projections;

/// <summary>
/// AstraFlow projection for Edition → EditionListResponse.
///
/// Pushes the SELECT clause to the database, avoiding full entity materialization
/// for list queries. All scalar fields and simple navigation expressions
/// (FallbackEdition.Name, Features.Count) are EF Core translatable.
///
/// NOTE: <c>Id</c> is projected as the raw Guid string. Callers MUST apply
/// <see cref="Core.Application.Abstractions.IIdEncryptionService"/> to the result
/// set after materialization when encrypted IDs are required in the API response.
/// </summary>
public sealed class EditionListProjection : IProjection<Edition, EditionListResponse>
{
    /// <summary>Gets the EF Core translatable expression projecting an <see cref="Edition"/> into an <see cref="EditionListResponse"/>.</summary>
    public Expression<Func<Edition, EditionListResponse>> Expression =>
        e => new EditionListResponse(
            e.Id.ToString(),
            e.Name,
            e.DisplayNameEn,
            e.DisplayNameAr,
            e.Tagline,
            e.RecommendationLabels,
            e.IsSystem,
            e.IsRetired,
            // Navigation property — EF Core 10 translates single-level nav.Name correctly
            e.FallbackEdition != null
                ? e.FallbackEdition.Name
                : null,
            // Collection count — EF Core translates .Count to SQL COUNT
            e.Features.Count,
            e.CreatedAt,
            // BaseMonthlyPriceUsd: USD monthly price (null = free or contact-sales edition)
            e.Prices.Where(p =>
                    p.Currency == Currency.USD && p.BillingCycle == BillingCycle.Monthly
                )
                .Select(p => (decimal?)p.Amount)
                .FirstOrDefault(),
            e.EditionCategoryId != null ? e.EditionCategoryId.ToString() : null,
            e.EditionCategory != null ? e.EditionCategory.DisplayNameEn : null,
            e.AllowMonthly,
            e.AllowYearly,
            e.AllowLifetime,
            e.AllowTrial,
            e.TierLevel,
            e.MaxActiveSubscriptions,
            e.IsSelfServiceEnabled,
            e.IsContactSalesOnly,
            // IsFree = commercial edition with no billing cycles and not contact-sales-only
            e.Scope != EditionScope.Internal
                && !e.AllowTrial
                && !e.AllowMonthly
                && !e.AllowYearly
                && !e.AllowLifetime
                && !e.IsContactSalesOnly,
            e.Scope == EditionScope.Internal
                ? nameof(EditionScope.Internal)
                : nameof(EditionScope.Commercial)
        );
}
