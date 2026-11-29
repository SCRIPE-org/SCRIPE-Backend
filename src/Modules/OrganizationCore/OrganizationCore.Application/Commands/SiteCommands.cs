using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new site
/// </summary>
public sealed record CreateSiteCommand(
    string Name,
    string? BranchId = null,
    string? Address = null,
    string? TimeZone = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Sites:"];
}

/// <summary>
/// Update an existing site
/// </summary>
public sealed record UpdateSiteCommand(
    string Id,
    string Name,
    string? BranchId = null,
    string? Address = null,
    string? TimeZone = null
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Sites:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "sites" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>SitesController</c>. Guards
    /// <c>Name</c> and <c>Address</c>. <see cref="TimeZone"/> is locale/config, not a
    /// restrictable business field, so it is intentionally out of scope here.
    /// Known limitation: <see cref="Address"/> is nullable and assigned unconditionally by
    /// <c>UpdateSiteCommandHandler</c> (no <c>!= null</c> guard), so a caller restricted from
    /// Address can still send <c>null</c> to silently clear it -- the same patch-safety
    /// trade-off <c>UpdateAdminCommand</c> documents for its own restricted fields.
    /// </summary>
    public string RestrictableResource => "sites";
}

/// <summary>
/// Delete a site (soft delete)
/// </summary>
public sealed record DeleteSiteCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Sites:"];
}
