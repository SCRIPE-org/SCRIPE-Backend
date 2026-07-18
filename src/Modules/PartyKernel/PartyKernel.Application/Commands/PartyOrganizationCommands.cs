using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new partyOrganization
/// </summary>
public sealed record CreatePartyOrganizationCommand(
Guid PartyId,
string LegalName,
string? TaxId
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyOrganizations:"];
}

/// <summary>
/// Update an existing partyOrganization
/// </summary>
public sealed record UpdatePartyOrganizationCommand(
    string Id,
    Guid PartyId,
    string LegalName,
    string? TaxId
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyOrganizations:"];
}

/// <summary>
/// Delete a partyOrganization (soft delete)
/// </summary>
public sealed record DeletePartyOrganizationCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyOrganizations:"];
}
