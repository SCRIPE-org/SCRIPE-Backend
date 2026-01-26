using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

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
