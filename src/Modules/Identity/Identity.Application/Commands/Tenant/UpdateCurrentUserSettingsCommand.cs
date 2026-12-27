using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Update current user's personal settings (per-user preferences).
/// </summary>
public sealed record UpdateCurrentUserSettingsCommand(string? UserSettingsJson = null)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when user settings change.</summary>
    public string[] CachePrefixesToInvalidate => ["UserSettings:"];

    /// <summary>Gets or sets the optimistic concurrency token for the user record.</summary>
    public byte[]? RowVersion { get; set; }
}
