using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Summary of an external identity provider login linked to an Admin or User account.
/// </summary>
public sealed record ExternalLoginItemDto(
    Guid Id,
    string ProviderName,
    string ProviderKey,
    string? Email,
    string? DisplayName,
    DateTime LinkedAt,
    DateTime? LastUsedAt
);

/// <summary>
/// Response returned when an external identity provider account is linked.
/// </summary>
public sealed record LinkedExternalLoginDto(Guid Id, string ProviderName, string? Email);

/// <summary>
/// Command to link an external identity provider to an admin account.
/// </summary>
public sealed record LinkAdminExternalAccountCommand(
    Guid AdminId,
    Guid IdentityProviderId,
    string ProviderName,
    string ProviderKey,
    string? Email,
    string? DisplayName,
    string? IdempotencyKey = null
) : ICommand<LinkedExternalLoginDto>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
}

/// <summary>
/// Command to unlink an external identity provider from an admin account.
/// </summary>
public sealed record UnlinkAdminExternalAccountCommand(Guid AdminId, Guid ExternalLoginId)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Command to link an external identity provider to a user account.
/// </summary>
public sealed record LinkUserExternalAccountCommand(
    Guid UserId,
    Guid IdentityProviderId,
    string ProviderName,
    string ProviderKey,
    string? Email,
    string? DisplayName,
    string? IdempotencyKey = null
) : ICommand<LinkedExternalLoginDto>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
}

/// <summary>
/// Command to unlink an external identity provider from a user account.
/// </summary>
public sealed record UnlinkUserExternalAccountCommand(Guid UserId, Guid ExternalLoginId)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
