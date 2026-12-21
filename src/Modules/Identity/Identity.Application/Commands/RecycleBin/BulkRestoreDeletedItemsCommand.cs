using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.RecycleBin;

/// <summary>
/// Command payload record used to execute state changes for bulk restoring deleted items.
/// </summary>
public sealed record BulkRestoreDeletedItemsCommand(List<BulkRestoreItem> Items)
    : ICommand<int>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when deleted items are bulk-restored.</summary>
    public string[] CachePrefixesToInvalidate =>
        [
            "RecycleBin:",
            "Tenant:",
            "Admin:",
            "CustomerAccount:",
            "Roles:",
            "UserGroup:",
            "MenuItems:",
            "Workspaces:",
            "AuthorizedNavigation:",
        ];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.RecycleBin.Enabled";
}
