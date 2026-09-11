using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new contactPoint
/// </summary>
public sealed record CreateContactPointCommand(
Guid PartyId,
ContactPointType Type,
string Value,
bool IsPrimary
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactPoints:"];
}

/// <summary>
/// Update an existing contactPoint
/// </summary>
public sealed record UpdateContactPointCommand(
    string Id,
    Guid PartyId,
    ContactPointType Type,
    string Value,
    bool IsPrimary
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactPoints:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "contactpoints" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the controller name. Guards
    /// <c>Value</c>, the actual contact detail (email/phone/etc) this record carries.
    /// </summary>
    public string RestrictableResource => "contactpoints";
}

/// <summary>
/// Delete a contactPoint (soft delete)
/// </summary>
public sealed record DeleteContactPointCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactPoints:"];
}
