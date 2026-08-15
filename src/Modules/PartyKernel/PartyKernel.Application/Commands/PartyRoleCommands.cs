using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new partyRole
/// </summary>
public sealed record CreatePartyRoleCommand(
Guid PartyId,
PartyRoleType RoleType,
DateTime ValidFrom,
DateTime? ValidTo
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRoles:"];
}

/// <summary>
/// Update an existing partyRole
/// </summary>
public sealed record UpdatePartyRoleCommand(
    string Id,
    Guid PartyId,
    PartyRoleType RoleType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRoles:"];
}

/// <summary>
/// Delete a partyRole (soft delete)
/// </summary>
public sealed record DeletePartyRoleCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRoles:"];
}
