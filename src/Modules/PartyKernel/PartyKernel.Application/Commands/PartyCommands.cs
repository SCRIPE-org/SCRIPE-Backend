using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new party
/// </summary>
public sealed record CreatePartyCommand(
PartyType Type,
string DisplayName,
Guid? LinkedAdminId,
Guid? LinkedUserId
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:"];
}

/// <summary>
/// Update an existing party
/// </summary>
public sealed record UpdatePartyCommand(
    string Id,
    PartyType Type,
    string DisplayName,
    Guid? LinkedAdminId,
    Guid? LinkedUserId
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:"];
}

/// <summary>
/// Delete a party (soft delete)
/// </summary>
public sealed record DeletePartyCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:"];
}
