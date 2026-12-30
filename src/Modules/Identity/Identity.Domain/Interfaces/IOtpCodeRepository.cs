using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// OTP code repository interface
/// </summary>
public interface IOtpCodeRepository : IRepository<OtpCode, Guid>
{
    /// <summary>Gets the latest unconsumed, unexpired OTP code matching email and purpose.</summary>
    Task<OtpCode?> GetLatestValidAsync(string email, int purpose, CancellationToken ct = default);

    /// <summary>Atomically increments failed verification attempts on an active OTP code.</summary>
    Task<int?> TryIncrementAttemptsAsync(
        Guid otpId,
        string expectedCode,
        string expectedEmail,
        int purpose,
        DateTime at,
        CancellationToken ct = default
    );

    /// <summary>Atomically consumes a matching active OTP code at the supplied UTC timestamp.</summary>
    Task<bool> TryConsumeAsync(
        Guid otpId,
        string expectedCode,
        string expectedEmail,
        int purpose,
        DateTime at,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically consumes an active OTP code by identifier and normalized email without requiring
    /// the raw code hash, used when consuming the backing OTP for an authenticated reset grant.
    /// </summary>
    Task<bool> TryConsumeByIdAsync(
        Guid otpId,
        string expectedEmail,
        int purpose,
        DateTime at,
        CancellationToken ct = default
    );

    /// <summary>Counts OTP codes issued for an email and purpose since <paramref name="since"/>.</summary>
    Task<int> CountRecentAsync(
        string email,
        int purpose,
        DateTime since,
        CancellationToken ct = default
    );

    /// <summary>Invalidates all active OTP codes for the specified email and purpose.</summary>
    Task InvalidateAllAsync(string email, int purpose, CancellationToken ct = default);

    /// <summary>Invalidates all active OTP codes associated with a user.</summary>
    Task InvalidateAllForCustomerAccountAsync(Guid customerAccountId, CancellationToken ct = default);

    /// <summary>Invalidates all active OTP codes associated with an operator.</summary>
    Task InvalidateAllForUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Deletes or purges expired OTP code records.</summary>
    Task CleanupExpiredAsync(CancellationToken ct = default);
}
