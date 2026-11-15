using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Passkey;

/// <summary>Rename a passkey (update the friendly device name).</summary>
public sealed record RenamePasskeyCommand(Guid PasskeyId, string NewName)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the optimistic concurrency token for the passkey record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a passkey is renamed.</summary>
    public string[] CachePrefixesToInvalidate => ["Passkeys:", "Admin:"];
}
