using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Atomic patch command for <c>PATCH /api/v1/account/preferences/record-display</c>.
/// Updates global record display defaults or a single registry override without clobbering
/// unrelated personal preferences, sibling registries, or Saved Views.
/// </summary>
/// <param name="Payload">Atomic record presentation preference patch payload.</param>
public sealed record PatchAccountRecordDisplayPreferencesCommand(
    PatchAccountRecordDisplayPreferencesRequest Payload
)
    : ICommand<AccountPreferencesDto>,
        IIdempotentCommand,
        IInvalidatesCache,
        ISovereignSelfAccountRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the preference record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when account preferences are updated.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["AccountPreferences:", "AccountContext:", "AccountDossier:"];
}
