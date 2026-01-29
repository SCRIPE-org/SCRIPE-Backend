using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// OTP code repository interface
/// </summary>
public interface IOtpCodeRepository : IRepository<OtpCode, Guid>
{
    Task<OtpCode?> GetValidCodeAsync(
        Guid? userId,
        Guid? adminId,
        string code,
        CancellationToken ct = default
    );
    Task<OtpCode?> GetLatestValidAsync(string email, int purpose, CancellationToken ct = default);
    Task<int> CountRecentAsync(
        string email,
        int purpose,
        DateTime since,
        CancellationToken ct = default
    );
    Task InvalidateAllAsync(string email, int purpose, CancellationToken ct = default);
    Task InvalidateAllForUserAsync(Guid userId, CancellationToken ct = default);
    Task InvalidateAllForAdminAsync(Guid adminId, CancellationToken ct = default);
    Task CleanupExpiredAsync(CancellationToken ct = default);
}
