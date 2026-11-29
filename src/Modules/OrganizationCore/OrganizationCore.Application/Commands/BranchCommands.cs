using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new branch
/// </summary>
public sealed record CreateBranchCommand(string Name, string BusinessUnitId, string? TimeZone)
    : ICommand<string>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Branches:"];
}

/// <summary>
/// Update an existing branch
/// </summary>
public sealed record UpdateBranchCommand(
    string Id,
    string Name,
    string BusinessUnitId,
    string? TimeZone
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Branches:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "branches" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>BranchesController</c>. Guards
    /// <c>Name</c>. <see cref="TimeZone"/> is locale/config, not a restrictable business field,
    /// so it is intentionally out of scope here.
    /// </summary>
    public string RestrictableResource => "branches";
}

/// <summary>
/// Delete a branch (soft delete)
/// </summary>
public sealed record DeleteBranchCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Branches:"];
}
