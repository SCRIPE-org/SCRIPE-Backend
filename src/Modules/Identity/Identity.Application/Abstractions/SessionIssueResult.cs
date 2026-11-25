using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;

namespace Identity.Application.Abstractions;

/// <summary>
/// Result returned by <see cref="ISessionIssuerService"/> containing the constructed
/// <see cref="TokenResponse"/>, persisted refresh token (if issued), and resolved admin claims model.
/// </summary>
public sealed record SessionIssueResult(
    TokenResponse Tokens,
    RefreshToken? IssuedRefreshToken,
    TokenGenerationModel? AdminTokenData,
    bool UsedPendingTicketChallenge
);
