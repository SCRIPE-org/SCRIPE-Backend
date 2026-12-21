namespace Identity.Application.Abstractions;

/// <summary>
/// JWT token generation service.
/// </summary>
public interface IJwtService
{
    /// <summary>
    /// Configured default access token lifetime in minutes (<c>Jwt:ExpiryMinutes</c>).
    /// </summary>
    int ExpiryMinutes { get; }

    /// <summary>
    /// Configured default refresh token lifetime in days (<c>Jwt:RefreshExpiryDays</c>).
    /// </summary>
    int RefreshExpiryDays { get; }

    /// <summary>
    /// Computes the UTC expiration timestamp for an access token issued at <paramref name="issuedAtUtc"/>
    /// (or the current UTC instant when omitted) using <paramref name="expiryMinutesOverride"/> or <see cref="ExpiryMinutes"/>.
    /// </summary>
    DateTime GetAccessTokenExpiresAtUtc(
        DateTimeOffset? issuedAtUtc = null,
        int? expiryMinutesOverride = null
    );

    /// <summary>
    /// Generate a lean access token for admin.
    /// Contains only identity claims: adminId, username, admin flag, tenantId, hierarchyPath.
    /// Authorization data (permissions, roles, FLS, scopes) is in the server-side cache.
    /// </summary>
    string GenerateAdminToken(
        Guid adminId,
        string username,
        Guid? tenantId,
        string? hierarchyPath = null,
        bool mustChangePassword = false,
        Guid? impersonatorAdminId = null,
        bool requireMfaEnrollment = false,
        DateTimeOffset? issuedAtUtc = null,
        int? expiryMinutesOverride = null
    );

    /// <summary>
    /// Generate an access token for a customer account.
    /// Includes tenantId claim so downstream services can resolve tenant context.
    /// </summary>
    string GenerateCustomerAccountToken(
        Guid customerAccountId,
        string username,
        Guid? tenantId = null,
        bool mustChangePassword = false,
        bool requireMfaEnrollment = false,
        DateTimeOffset? issuedAtUtc = null,
        int? expiryMinutesOverride = null
    );

    /// <summary>
    /// Generate refresh token.
    /// </summary>
    string GenerateRefreshToken();

    /// <summary>
    /// Identifies the outgoing relay response only. Same-request issuance uses the family
    /// validated at minting. Preissued tokens must still pass all current checks.
    /// Never use this method for inbound authentication or authorization.
    /// </summary>
    string? GetRelayResponsePrincipalType(string token);

    /// <summary>
    /// Validate and extract claims from token.
    /// </summary>
    (bool isValid, Guid? userId, string? username) ValidateToken(string token);
}
