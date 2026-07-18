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
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyPeople:"];
}

/// <summary>
/// Delete a partyPerson (soft delete)
/// </summary>
public sealed record DeletePartyPersonCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyPeople:"];
}
