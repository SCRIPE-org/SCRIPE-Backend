namespace Core.Application.Abstractions;

/// <summary>
/// Validates bearer Personal Access Tokens (<c>scr_pat_...</c>) against persistence,
/// revocation, expiry, IP CIDR allowlists, owner account state, and scope intersection.
/// </summary>
public interface IPersonalAccessTokenAuthenticator
{
    /// <summary>Authenticates a raw <c>scr_pat_...</c> token for an incoming HTTP request.</summary>
    Task<PersonalAccessTokenValidationResult> AuthenticateAsync(
        string rawToken,
        string? clientIpAddress,
        CancellationToken ct = default
    );

    /// <summary>
    /// Verifies that an existing Personal Access Token identified by <paramref name="patId"/>
    /// remains active, non-deleted, non-revoked, and non-expired.
    /// </summary>
    Task<bool> IsTokenActiveAsync(Guid patId, CancellationToken ct = default) =>
        Task.FromResult(false);
}
