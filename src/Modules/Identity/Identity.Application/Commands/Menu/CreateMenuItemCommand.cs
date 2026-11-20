using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for create menu item command.
/// Contains fields such as Slug, NameEn, NameAr, Href.
/// </summary>
public sealed record CreateMenuItemCommand(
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
    Guid? WorkspaceId = null,
    bool RequiresTenantContext = false
) : ICommand<Guid>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>
    /// Gets or sets the idempotency key for deduplicating retried requests.
    /// </summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Gets the cache key prefixes invalidated when this command completes.
    /// </summary>
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "AuthorizedNavigation:"];
}
