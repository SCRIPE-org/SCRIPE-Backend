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
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyOrganizations:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "partyorganizations" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the controller name. Guards
    /// <c>LegalName</c> and <c>TaxId</c> (a tax/financial identifier). <c>TaxId</c> is nullable
    /// and the handler assigns it unconditionally (no <c>!= null</c> guard) -- a caller
    /// restricted on it can still send an explicit <c>null</c> to silently clear it, the same
    /// accepted patch-safety trade-off <c>UpdateAdminCommandHandler</c> documents for its own
    /// nullable fields.
    /// </summary>
    public string RestrictableResource => "partyorganizations";
}

/// <summary>
/// Delete a partyOrganization (soft delete)
/// </summary>
public sealed record DeletePartyOrganizationCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyOrganizations:"];
}
