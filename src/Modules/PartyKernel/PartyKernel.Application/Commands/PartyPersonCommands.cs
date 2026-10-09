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
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyPeople:"];
}

/// <summary>
/// Update an existing partyPerson
/// </summary>
public sealed record UpdatePartyPersonCommand(
    string Id,
    Guid PartyId,
    string FirstName,
    string LastName,
    DateTime? DateOfBirth,
    bool IsMinor
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyPeople:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the canonical permission resource
    /// <c>party-people</c> used by this controller and its permission definitions. Guards
    /// <c>FirstName</c>, <c>LastName</c>, <c>DateOfBirth</c>, and <c>IsMinor</c> -- youth-data/
    /// child-safety-adjacent fields, requiring rigorous access sensitivity enforcement.
    ///
    /// <para>
    /// <c>DateOfBirth</c> is nullable and the handler assigns it unconditionally (no
    /// <c>!= null</c> guard) -- a caller restricted on it can still send an explicit
    /// <c>null</c> to silently clear it, the same accepted patch-safety trade-off
    /// <c>UpdateAdminCommandHandler</c> documents for its own nullable fields.
    /// </para>
    ///
    /// <para>
    /// <c>IsMinor</c> is a non-nullable <c>bool</c>, so it carries the general limitation
    /// <c>Core.Application.Behaviors.FieldRestrictionEnforcementBehavior{TRequest,TResponse}</c>
    /// already documents for restricted booleans: a caller restricted on it can still send the CLR default
    /// (<c>false</c>) without being blocked, because that value is indistinguishable from
    /// "not sent". Flagged explicitly here rather than left implicit, given this flag's
    /// child-safety sensitivity.
    /// </para>
    /// </summary>
    public string RestrictableResource => "party-people";
}

/// <summary>
/// Delete a partyPerson (soft delete)
/// </summary>
public sealed record DeletePartyPersonCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyPeople:"];
}
