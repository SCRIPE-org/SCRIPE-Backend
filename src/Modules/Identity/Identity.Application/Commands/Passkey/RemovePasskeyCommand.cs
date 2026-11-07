using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Remove a passkey. Requires step-up authentication (recent JWT or 2FA).
/// </summary>
public sealed record RemovePasskeyCommand(Guid PasskeyId) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
