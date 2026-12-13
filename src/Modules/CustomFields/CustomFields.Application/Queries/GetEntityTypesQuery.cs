using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// Get all registered entity-type entries from the cross-module EntityTypeRegistry.
/// Cached for 1 hour as entity types are registered at startup and immutable at runtime.
/// </summary>
public sealed record GetEntityTypesQuery()
    : IQuery<Result<IReadOnlyList<EntityTypeResponse>>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => "CustomFields:EntityTypes";
    public TimeSpan? Expiration => TimeSpan.FromHours(1);

    /// <inheritdoc />
    public string RequiredFeatureName => "CustomFields.Enabled";
}
