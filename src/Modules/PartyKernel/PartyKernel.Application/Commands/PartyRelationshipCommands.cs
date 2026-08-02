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
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRelationships:"];
}

/// <summary>
/// Delete a partyRelationship (soft delete)
/// </summary>
public sealed record DeletePartyRelationshipCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRelationships:"];
}
