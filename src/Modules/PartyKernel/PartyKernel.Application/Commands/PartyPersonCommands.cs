using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new partyPerson
/// </summary>
public sealed record CreatePartyPersonCommand(
Guid PartyId,
string FirstName,
string LastName,
DateTime? DateOfBirth,
bool IsMinor
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyPeople:"];
    public string RestrictableResource => "party-people";
}

/// <summary>
/// Update an existing partyPerson
/// </summary>
public sealed record UpdatePartyPersonCommand(
    Guid Id,
    Guid PartyId,
    string FirstName,
    string LastName,
    DateTime? DateOfBirth,
    bool IsMinor
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyPeople:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the canonical permission resource
    /// <c>party-people</c> used by this controller and its permission definitions. This request is
    /// a full replacement, not a patch: null DateOfBirth and false IsMinor are meaningful writes.
    /// Per-property reflection cannot distinguish either from an omitted/default value, so the
    /// blanket marker rejects the entire update whenever any field on this resource is restricted.
    /// </summary>
    public string RestrictableResource => "party-people";
}

/// <summary>
/// Delete a partyPerson (soft delete)
/// </summary>
public sealed record DeletePartyPersonCommand(Guid Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyPeople:"];
}
