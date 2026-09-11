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
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRoles:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "partyroles" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the controller name. No live
    /// PII/financial restriction candidate is identified for this resource today; wired for
    /// mechanism consistency across write handlers.
    /// </summary>
    public string RestrictableResource => "partyroles";
}

/// <summary>
/// Delete a partyRole (soft delete)
/// </summary>
public sealed record DeletePartyRoleCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRoles:"];
}
