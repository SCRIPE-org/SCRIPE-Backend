namespace Identity.Application.Abstractions;

/// <summary>
/// JWT token generation service
/// </summary>
public interface IJwtService
{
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
        bool mustChangePassword = false
    );

    /// <summary>
    /// Generate access token for user.
    /// Includes tenantId claim so downstream services can resolve tenant context.
    /// </summary>
    string GenerateUserToken(Guid userId, string username, Guid? tenantId = null);

    /// <summary>
    /// Generate refresh token
    /// </summary>
    string GenerateRefreshToken();

    /// <summary>
    /// Validate and extract claims from token
    /// </summary>
    (bool isValid, Guid? userId, string? username) ValidateToken(string token);
}

/// <summary>
/// Password hashing service
/// </summary>
public interface IPasswordHasher
{
    /// <summary>
    /// Hash a password
    /// </summary>
    string Hash(string password);

    /// <summary>
    /// Verify a password against a hash
    /// </summary>
    bool Verify(string password, string hash);
}
