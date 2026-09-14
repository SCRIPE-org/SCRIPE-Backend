using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new partyRelationship
/// </summary>
public sealed record CreatePartyRelationshipCommand(
Guid SourcePartyId,
Guid TargetPartyId,
PartyRelationshipType RelationshipType,
DateTime ValidFrom,
DateTime? ValidTo
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRelationships:"];
}

/// <summary>
/// Update an existing partyRelationship
/// </summary>
public sealed record UpdatePartyRelationshipCommand(
    string Id,
    Guid SourcePartyId,
    Guid TargetPartyId,
    PartyRelationshipType RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRelationships:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "partyrelationships" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the controller name. Guards
    /// <c>RelationshipType</c>, which encodes real personal associations (who is related to
    /// whom and how).
    /// </summary>
    public string RestrictableResource => "partyrelationships";
}

/// <summary>
/// Delete a partyRelationship (soft delete)
/// </summary>
public sealed record DeletePartyRelationshipCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRelationships:"];
}
