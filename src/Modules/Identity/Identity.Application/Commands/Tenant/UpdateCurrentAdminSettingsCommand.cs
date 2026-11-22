using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Update current admin's personal settings (per-admin preferences).
/// </summary>
public sealed record UpdateCurrentAdminSettingsCommand(string? AdminSettingsJson = null)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when admin settings change.</summary>
    public string[] CachePrefixesToInvalidate => ["Admin:", "AdminSettings:"];

    /// <summary>Gets or sets the optimistic concurrency token for the admin record.</summary>
    public byte[]? RowVersion { get; set; }
}
