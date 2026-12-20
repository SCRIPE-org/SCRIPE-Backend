using Identity.Domain.Enums;

namespace Identity.Application.Abstractions;

/// <summary>
/// OTP (One-Time Password) service abstraction.
/// </summary>
public interface IOtpService
{
    /// <summary>
    /// Generate and store a new OTP code for a user.
    /// </summary>
    /// <param name="customerAccountId">Customer account ID (null for admin).</param>
    /// <param name="adminId">Admin ID (null for user).</param>
    /// <param name="email">Email address associated with OTP.</param>
    /// <param name="phoneNumber">Phone number (optional).</param>
    /// <param name="purpose">OTP purpose type.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Generated OTP code.</returns>
    Task<string> GenerateOtpAsync(
        Guid? customerAccountId,
        Guid? adminId,
        string email,
        string? phoneNumber,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Generates and persists a new OTP code, returning both the raw code and persisted record ID.
    /// </summary>
    Task<OtpIssueResult> GenerateOtpWithMetadataAsync(
        Guid? customerAccountId,
        Guid? adminId,
        string email,
        string? phoneNumber,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Atomically consumes a previously verified OTP code within an outer unit-of-work transaction
    /// without starting a nested transaction. Validates <paramref name="expectedCode"/> when provided.
    /// </summary>
    Task<bool> ConsumeByIdAsync(
        Guid otpId,
        string email,
        OtpPurpose purpose,
        string? expectedCode = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Verify an OTP code.
    /// </summary>
    /// <param name="email">Email address associated with OTP.</param>
    /// <param name="code">OTP code to verify.</param>
    /// <param name="purpose">OTP purpose type.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if valid, false otherwise.</returns>
    Task<OtpVerificationResult> VerifyOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Check if an OTP code is valid WITHOUT consuming/invalidating it.
    /// Used for intermediate steps like workspace selection where the OTP
    /// must remain valid until the final reset step.
    /// </summary>
    Task<OtpVerificationResult> PeekOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Check if user can request a new OTP (respects resend limits).
    /// </summary>
    /// <param name="email">Email address.</param>
    /// <param name="purpose">OTP purpose type.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Result indicating if send is allowed.</returns>
    Task<OtpSendCheckResult> CanSendOtpAsync(
        string email,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Invalidate all pending OTPs for a user/email.
    /// </summary>
    Task InvalidateAllOtpsAsync(
        string email,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default
    );
}
