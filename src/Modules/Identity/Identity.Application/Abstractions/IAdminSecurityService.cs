using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;

namespace Identity.Application.Abstractions;

/// <summary>
/// Service for extracting security-related data from admin roles for token generation.
/// Centralizes logic for roles, permissions, FLS, and scoping extraction.
/// </summary>
public interface IAdminSecurityService
{
    /// <summary>
    /// Extracts all token generation data from an admin with loaded roles.
    /// </summary>
    /// <param name="admin">Admin entity with AdminRoles -> Roles -> RolePermissions loaded</param>
    /// <returns>TokenGenerationModel containing all extracted data</returns>
    TokenGenerationModel ExtractTokenData(global::Identity.Domain.Entities.User admin);
}
