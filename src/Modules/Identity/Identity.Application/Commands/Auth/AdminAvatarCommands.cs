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
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["AdminAvatar:"];
}

/// <summary>
/// Remove admin profile avatar.
/// </summary>
public sealed record RemoveAdminAvatarCommand(Guid AdminId) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
