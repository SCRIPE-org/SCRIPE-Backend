using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for update menu item command.
/// Contains fields such as Id, Slug, NameEn, NameAr.
/// </summary>
public sealed record UpdateMenuItemCommand(
    Guid Id,
    string Slug,
    string NameEn,
    string NameAr,
    string? Href,
    string? Icon,
    int Order,
    Guid? ParentMenuItemId,
    string? Resource,
    string? TenantScopeJson,
    string? FeatureFlag,
    bool IsActive,
    Guid? WorkspaceId = null,
    bool RequiresTenantContext = false
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>
    /// Gets or sets the idempotency key for deduplicating retried requests.
    /// </summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Gets or sets the concurrency token used for optimistic locking.
    /// </summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>
    /// Gets the cache key prefixes invalidated when this command completes.
    /// </summary>
    public string[] CachePrefixesToInvalidate =>
        ["Roles:", "MenuItems:", "AuthorizedNavigation:"];
}
