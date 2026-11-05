using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>Revokes an active ScopeGrant by its ID.</summary>
/// <summary>
/// Represents the RevokeScopedAccessCommand type.
/// </summary>
public sealed record RevokeScopedAccessCommand(string GrantId) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
