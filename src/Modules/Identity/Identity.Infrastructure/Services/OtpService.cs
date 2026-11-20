using System.Text;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// OTP generation, keyed HMAC verification, and resend-throttling service.
/// </summary>
public sealed partial class OtpService : IOtpService
{
    private readonly IOtpCodeRepository _otpRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly VerificationSettings _settings;
    private readonly byte[] _codeVerifierKey;

    /// <summary>
    /// Initializes a new instance of the <see cref="OtpService"/> class.
    /// </summary>
    /// <param name="otpRepository">OTP code persistence repository.</param>
    /// <param name="unitOfWork">Unit-of-work transaction boundary.</param>
    /// <param name="settings">Verification code policy and verifier key settings.</param>
    public OtpService(
        IOtpCodeRepository otpRepository,
        IUnitOfWork unitOfWork,
        IOptions<VerificationSettings> settings
    )
    {
        _otpRepository = otpRepository;
        _unitOfWork = unitOfWork;
        _settings = settings.Value;
        if (string.IsNullOrWhiteSpace(_settings.VerifierKey) || _settings.VerifierKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Verification:VerifierKey must be configured with at least 32 characters before OTP verification can be used."
            );
        }

        _codeVerifierKey = Encoding.UTF8.GetBytes(_settings.VerifierKey);
    }

    /// <inheritdoc />
    public async Task<string> GenerateOtpAsync(
        Guid? userId,
        Guid? adminId,
        string email,
        string? phoneNumber,
        OtpPurpose purpose,
        CancellationToken ct = default
    )
    {
        await _otpRepository.InvalidateAllAsync(email, (int)purpose, ct);

        var code = GenerateCode(_settings.CodeLength);

        var otp = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            AdminId = adminId,
            Email = email,
            Code = string.Empty,
            Purpose = (int)purpose,
            ExpiresAt = DateTime.UtcNow.AddMinutes(GetExpirationMinutes(purpose)),
            MaxAttempts = _settings.MaxVerificationAttempts,
            Attempts = 0,
            IsUsed = false,
        };

        otp.Code = CreateCodeVerifier(otp, code);
        await _otpRepository.AddAsync(otp, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return code;
    }

    /// <inheritdoc />
    public Task<OtpVerificationResult> VerifyOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        CancellationToken ct = default
    ) => EvaluateOtpAsync(email, code, purpose, consumeOnMatch: true, ct);

    /// <inheritdoc />
    public Task<OtpVerificationResult> PeekOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        CancellationToken ct = default
    ) => EvaluateOtpAsync(email, code, purpose, consumeOnMatch: false, ct);

    /// <inheritdoc />
    public async Task<OtpSendCheckResult> CanSendOtpAsync(
        string email,
        OtpPurpose purpose,
        CancellationToken ct = default
    )
    {
        // Offset windowStart because OtpCode exposes ExpiresAt rather than CreatedAt.
        var expiryMinutes = GetExpirationMinutes(purpose);
        var windowStart = DateTime.UtcNow.AddMinutes(
            -(_settings.ResendWindowMinutes - expiryMinutes)
        );
        var recentCount = await _otpRepository.CountRecentAsync(
            email,
            (int)purpose,
            windowStart,
            ct
        );

        if (recentCount >= _settings.MaxResendAttempts)
        {
            var retryAfter = _settings.ResendCooldownMinutes * 60;
            return new OtpSendCheckResult(
                false,
                $"Too many attempts. Please try again after {_settings.ResendCooldownMinutes} minutes.",
                retryAfter,
                0
            );
        }

        return new OtpSendCheckResult(true, null, null, _settings.MaxResendAttempts - recentCount);
    }

    /// <inheritdoc />
    public async Task InvalidateAllOtpsAsync(
        string email,
        OtpPurpose purpose,
        CancellationToken ct = default
    )
    {
        await _otpRepository.InvalidateAllAsync(email, (int)purpose, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    private Task<OtpVerificationResult> EvaluateOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        bool consumeOnMatch,
        CancellationToken ct
    ) =>
        _unitOfWork.ExecuteInTransactionAsync(
            async transactionCt =>
            {
                var otp = await _otpRepository.GetLatestValidAsync(
                    email,
                    (int)purpose,
                    transactionCt
                );

                if (otp is null)
                    return new OtpVerificationResult(false, "No valid verification code found");

                if (otp.IsUsed)
                    return new OtpVerificationResult(
                        false,
                        "Verification code has already been used"
                    );

                var now = DateTime.UtcNow;
                if (otp.ExpiresAt <= now)
                    return new OtpVerificationResult(false, "Verification code has expired");

                if (otp.Attempts >= otp.MaxAttempts)
                    return new OtpVerificationResult(
                        false,
                        "Maximum verification attempts exceeded",
                        0
                    );

                if (!MatchesCode(otp, code))
                {
                    var attempts = await _otpRepository.TryIncrementAttemptsAsync(
                        otp.Id,
                        otp.Code,
                        email,
                        (int)purpose,
                        now,
                        transactionCt
                    );
                    var remaining = attempts.HasValue
                        ? Math.Max(0, otp.MaxAttempts - attempts.Value)
                        : 0;
                    return new OtpVerificationResult(false, "Invalid verification code", remaining);
                }

                if (
                    consumeOnMatch
                    && !await _otpRepository.TryConsumeAsync(
                        otp.Id,
                        otp.Code,
                        email,
                        (int)purpose,
                        now,
                        transactionCt
                    )
                )
                {
                    return new OtpVerificationResult(
                        false,
                        "Verification code is no longer valid",
                        0
                    );
                }

                return new OtpVerificationResult(true);
            },
            ct
        );

    private int GetExpirationMinutes(OtpPurpose purpose) =>
        purpose == OtpPurpose.PasswordReset
            ? _settings.PasswordResetExpirationMinutes
            : _settings.ExpirationMinutes;
}
