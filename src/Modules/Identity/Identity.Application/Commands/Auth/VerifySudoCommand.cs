using Core.Application.Abstractions;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Elevates the caller's current authenticated session into Sudo mode after validating credential
/// strength against the mandatory server-side factor policy.
/// </summary>
public sealed record VerifySudoCommand(VerifySudoRequest Request)
    : ICommand<SudoVerifyResponseDto>,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    /// <summary>Gets or initializes the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
