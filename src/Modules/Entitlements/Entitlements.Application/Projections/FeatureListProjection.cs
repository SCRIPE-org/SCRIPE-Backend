
using System.Linq.Expressions;
using AstraFlow.Mapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Projections;

/// <summary>
/// AstraFlow projection for Feature → FeatureListResponse.
///
/// Pushes the SELECT clause to the database, avoiding full entity materialization
/// for list queries. Covers all flat scalar fields; the enum ValueType is serialized
/// via <c>.ToString()</c> which EF Core translates to a string-comparison column read.
///
/// NOTE: <c>Id</c> is projected as the raw Guid string. Callers MUST apply
/// <see cref="Core.Application.Abstractions.IIdEncryptionService"/> to the result
/// set after materialization when encrypted IDs are required in the API response.
/// </summary>
public sealed class FeatureListProjection : IProjection<Feature, FeatureListResponse>
{
    public Expression<Func<Feature, FeatureListResponse>> Expression =>
        f => new FeatureListResponse(
            f.Id.ToString(),
            f.Name,
            f.DisplayNameEn,
            f.DisplayNameAr,
            f.Category,
            f.SortOrder,
            f.IsVisibleInUI,
            f.ValueType.ToString(),
            f.DefaultValue,
            f.Module,
            f.IsSystem,
            f.IsMarketingOnly,
            f.CreatedAt
        );
}
