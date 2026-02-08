namespace Identity.Application.Abstractions;

/// <summary>
/// JWT token generation service
/// </summary>
public interface IJwtService
{
    /// <summary>
    /// Generate access token for admin with field-level security and permission scopes
    /// </summary>
    /// <param name="restrictedFields">Map of Resource -> Fields that should be hidden</param>
    /// <param name="permissionScopes">Map of Permission Code -> Scope Override (e.g., "all_tenants")</param>
    string GenerateAdminToken(
        Guid adminId,
        string username,
        IEnumerable<string> roles,
        IEnumerable<string> permissions,
        Guid? tenantId,
        string? hierarchyPath = null,
        Dictionary<string, List<string>>? restrictedFields = null,
        Dictionary<string, string>? permissionScopes = null
    );

    /// <summary>
    /// Generate access token for user
    /// </summary>
    string GenerateUserToken(Guid userId, string username);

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
