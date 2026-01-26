using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Admin repository interface
/// </summary>
public interface IAdminRepository : IRepository<Admin, Guid>
{
    Task<Admin?> GetByUsernameAsync(string username, CancellationToken ct = default);
    Task<Admin?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<bool> UsernameExistsAsync(string username, Guid? excludeId = null, CancellationToken ct = default);
    Task<Admin?> GetWithRolesAsync(Guid id, CancellationToken ct = default);
}

/// <summary>
/// User repository interface
/// </summary>
public interface IUserRepository : IRepository<User, Guid>
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default);
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<User?> GetByPhoneAsync(string phone, CancellationToken ct = default);
    Task<bool> UsernameExistsAsync(string username, Guid? excludeId = null, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, Guid? excludeId = null, CancellationToken ct = default);
}

/// <summary>
/// Role repository interface
/// </summary>
public interface IRoleRepository : IRepository<Role, Guid>
{
    Task<Role?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<Role?> GetWithPermissionsAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Role>> GetBySiteAsync(Guid? siteId, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default);
}

/// <summary>
/// Permission repository interface
/// </summary>
public interface IPermissionRepository : IRepository<Permission, Guid>
{
    Task<Permission?> GetByCodeAsync(string resource, string action, CancellationToken ct = default);
    Task<IReadOnlyList<Permission>> GetByCategoryAsync(string category, CancellationToken ct = default);
    Task<IReadOnlyList<Permission>> GetByRoleIdAsync(Guid roleId, CancellationToken ct = default);
}

/// <summary>
/// Site repository interface
/// </summary>
public interface ISiteRepository : IRepository<Site, Guid>
{
    Task<Site?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<IReadOnlyList<Site>> GetChildrenAsync(Guid parentId, CancellationToken ct = default);
    Task<IReadOnlyList<Site>> GetDescendantsAsync(Guid siteId, CancellationToken ct = default);
    Task<IReadOnlyList<Site>> GetAncestorsAsync(Guid siteId, CancellationToken ct = default);
    Task<Site?> GetRootAsync(Guid siteId, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default);
}

/// <summary>
/// Refresh token repository interface
/// </summary>
public interface IRefreshTokenRepository : IRepository<RefreshToken, Guid>
{
    Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken ct = default);
    Task RevokeAllForUserAsync(Guid userId, string? reason = null, CancellationToken ct = default);
    Task RevokeAllForAdminAsync(Guid adminId, string? reason = null, CancellationToken ct = default);
    Task CleanupExpiredAsync(CancellationToken ct = default);
}

/// <summary>
/// OTP code repository interface
/// </summary>
public interface IOtpCodeRepository : IRepository<OtpCode, Guid>
{
    Task<OtpCode?> GetValidCodeAsync(Guid? userId, Guid? adminId, string code, CancellationToken ct = default);
    Task InvalidateAllForUserAsync(Guid userId, CancellationToken ct = default);
    Task InvalidateAllForAdminAsync(Guid adminId, CancellationToken ct = default);
    Task CleanupExpiredAsync(CancellationToken ct = default);
}
