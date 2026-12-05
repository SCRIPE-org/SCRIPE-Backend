using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new businessUnit
/// </summary>
public sealed record CreateBusinessUnitCommand(
    string Name,
    string LegalEntityId,
    string? ParentBusinessUnitId
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["BusinessUnits:"];
}

/// <summary>
/// Update an existing businessUnit
/// </summary>
public sealed record UpdateBusinessUnitCommand(
    string Id,
    string Name,
    string LegalEntityId,
    string? ParentBusinessUnitId
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["BusinessUnits:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "business-units" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>BusinessUnitsController</c>.
    /// Guards <c>Name</c>. <see cref="ParentBusinessUnitId"/> is a structural tree-composition
    /// FK, not a restrictable business field, so it is intentionally out of scope here.
    /// </summary>
    public string RestrictableResource => "business-units";
}

/// <summary>
/// Delete a businessUnit (soft delete)
/// </summary>
public sealed record DeleteBusinessUnitCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["BusinessUnits:"];
}
