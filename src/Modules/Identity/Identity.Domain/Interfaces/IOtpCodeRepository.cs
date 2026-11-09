using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// OTP code repository interface
/// </summary>
public interface IOtpCodeRepository : IRepository<OtpCode, Guid>
{
    Task<OtpCode?> GetLatestValidAsync(string email, int purpose, CancellationToken ct = default);
    Task<int?> TryIncrementAttemptsAsync(
        Guid otpId,
        string expectedCode,
        string expectedEmail,
        int purpose,
        DateTime at,
        CancellationToken ct = default
    );
    Task<bool> TryConsumeAsync(
        Guid otpId,
        string expectedCode,
        string expectedEmail,
        int purpose,
        DateTime at,
        CancellationToken ct = default
    );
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
