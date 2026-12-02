using AstraFlow.Mapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// Declared AstraFlow mapping rule for complex Entitlements entities, delegating projections
/// to compile-time source-generated <c>[AstraGenerateMapping]</c> mappers.
/// </summary>
public sealed class EntitlementsMappingRule : IDeclaredObjectMappingRule
{
    /// <summary>
    /// Explicit mapping pairs handled by this rule.
    /// Simple flat pairs are served by <see cref="EntitlementsConventionProfile"/>.
    /// </summary>
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Edition, EditionResponse>(),
        ObjectMappingPair.Create<Edition, EditionListResponse>(),
        ObjectMappingPair.Create<TenantSubscription, SubscriptionResponse>(),
        ObjectMappingPair.Create<TenantSubscription, SubscriptionListResponse>(),
        ObjectMappingPair.Create<TenantFeatureOverride, FeatureOverrideResponse>(),
        ObjectMappingPair.Create<Invoice, InvoiceResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    /// <summary>
    /// Initializes a new instance of <see cref="EntitlementsMappingRule"/>.
    /// </summary>
    public EntitlementsMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    /// <summary>
    /// Gets the declared source/destination pairs owned by this rule.
    /// </summary>
    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    /// <summary>
    /// Determines whether this rule handles mapping between <paramref name="sourceType"/> and <paramref name="destinationType"/>.
    /// </summary>
    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair =>
            pair.SourceType == sourceType && pair.DestinationType == destinationType
        );

    /// <summary>
    /// Maps an Entitlements domain entity to the requested destination DTO type.
    /// </summary>
    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        return source switch
        {
            Edition edition when destinationType == typeof(EditionResponse) => edition.ToResponse(
                _ids,
                mapper
            ),
            Edition edition when destinationType == typeof(EditionListResponse) =>
                edition.ToListResponse(_ids),
            TenantSubscription subscription when destinationType == typeof(SubscriptionResponse) =>
                subscription.ToResponse(_ids),
            TenantSubscription subscription
                when destinationType == typeof(SubscriptionListResponse) =>
                subscription.ToListResponse(_ids),
            TenantFeatureOverride featureOverride
                when destinationType == typeof(FeatureOverrideResponse) =>
                featureOverride.ToResponse(_ids),
            Invoice invoice when destinationType == typeof(InvoiceResponse) => invoice.ToResponse(
                _ids,
                mapper
            ),
            _ => throw new InvalidOperationException(
                $"No Entitlements mapping from '{source?.GetType().FullName}' to '{destinationType.FullName}'."
            ),
        };
    }
}
