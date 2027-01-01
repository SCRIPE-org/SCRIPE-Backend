using Core.Application.Abstractions;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Withdraws a single permanent OAuth/OIDC app authorization owned by the current signed-in
/// <c>User</c> or <c>CustomerAccount</c> principal, atomically revoking the authorization,
/// all linked tokens, and writing a distributed fast-reject revocation stamp.
/// </summary>
/// <param name="AuthorizationId">Opaque OpenIddict authorization identifier to revoke.</param>
public sealed record WithdrawAccountAppAuthorizationCommand(string AuthorizationId)
    : ICommand,
        IIdempotentCommand,
        ISovereignSelfAccountRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
