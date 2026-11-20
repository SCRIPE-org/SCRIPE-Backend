using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Upload or replace admin profile avatar.
/// Returns the new image URL.
/// </summary>
public sealed record UpdateAdminAvatarCommand(Guid AdminId, Stream ImageStream, string FileName)
    : ICommand<string>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the administrator record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when an administrator avatar is updated.</summary>
    public string[] CachePrefixesToInvalidate => ["AdminAvatar:", "AccountDossier:", "Admin:"];
}
