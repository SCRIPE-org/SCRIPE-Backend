using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for PUT /api/v1/account/preferences.
/// </summary>
/// <param name="Payload">Workstation and regional preferences update payload.</param>
public sealed record UpdateAccountPreferencesCommand(UpdateAccountPreferencesRequest Payload)
    : ICommand<AccountPreferencesDto>,
        IIdempotentCommand,
        IInvalidatesCache,
        ISovereignSelfAccountRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the preference record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when account preferences are updated (navigation is user-stamped in handler).</summary>
    public string[] CachePrefixesToInvalidate =>
        ["AccountPreferences:", "AccountContext:", "AccountDossier:"];
}
