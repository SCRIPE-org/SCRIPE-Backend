using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;

namespace Identity.Application.Abstractions;

/// <summary>
/// Service for extracting security-related data from user roles for token generation.
/// Centralizes logic for roles, permissions, FLS, and scoping extraction.
/// </summary>
public interface IUserSecurityService
{
    /// <summary>
    /// Extracts all token generation data from a user with loaded roles.
    /// </summary>
    /// <param name="user">User entity with UserRoles -> Roles -> RolePermissions loaded</param>
    /// <returns>TokenGenerationModel containing all extracted data</returns>
    TokenGenerationModel ExtractTokenData(global::Identity.Domain.Entities.User user);
}
