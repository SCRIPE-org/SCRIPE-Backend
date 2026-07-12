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
) : ICommand<string>, IInvalidatesCache
{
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
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["PartyRelationships:"];
}

/// <summary>
/// Delete a partyRelationship (soft delete)
/// </summary>
public sealed record DeletePartyRelationshipCommand(string Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["PartyRelationships:"];
}
