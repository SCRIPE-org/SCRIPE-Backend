using System.Security.Cryptography;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// OTP service implementation.
/// </summary>
public sealed class OtpService : IOtpService
{
    private readonly IOtpCodeRepository _otpRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly VerificationSettings _settings;

    public OtpService(
        IOtpCodeRepository otpRepository,
        IUnitOfWork unitOfWork,
        IOptions<VerificationSettings> settings
    )
    {
        _otpRepository = otpRepository;
        _unitOfWork = unitOfWork;
        _settings = settings.Value;
    }

    public async Task<string> GenerateOtpAsync(
        Guid? userId,
        Guid? adminId,
        string email,
        string? phoneNumber,
        OtpPurpose purpose,
        CancellationToken ct = default
    )
    {
        // Invalidate any existing OTPs for this email+purpose so only one valid
        // code exists at a time. Both invalidations and the new insert are committed
        // in the single SaveChangesAsync below (atomic).
        await _otpRepository.InvalidateAllAsync(email, (int)purpose, ct);

        // Generate random code
        var code = GenerateCode(_settings.CodeLength);

        // Create OTP entity
        var otp = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            AdminId = adminId,
            Email = email,
            Code = code,
            Purpose = (int)purpose,
            ExpiresAt = DateTime.UtcNow.AddMinutes(GetExpirationMinutes(purpose)),
            MaxAttempts = _settings.MaxVerificationAttempts,
            Attempts = 0,
            IsUsed = false,
        };

        await _otpRepository.AddAsync(otp, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return code;
    }

    public async Task<OtpVerificationResult> VerifyOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        CancellationToken ct = default
    )
    {
        var otp = await _otpRepository.GetLatestValidAsync(email, (int)purpose, ct);

        if (otp is null)
        {
            return new OtpVerificationResult(false, "No valid verification code found");
        }

        if (otp.IsUsed)
        {
            return new OtpVerificationResult(false, "Verification code has already been used");
        }

        if (otp.ExpiresAt < DateTime.UtcNow)
        {
            return new OtpVerificationResult(false, "Verification code has expired");
        }

        if (otp.Attempts >= otp.MaxAttempts)
        {
            return new OtpVerificationResult(false, "Maximum verification attempts exceeded", 0);
        }

        // Increment attempts
        otp.Attempts++;

        var storedBytes = System.Text.Encoding.UTF8.GetBytes(otp.Code.PadRight(code.Length, '\0'));
        var inputBytes  = System.Text.Encoding.UTF8.GetBytes(code.PadRight(otp.Code.Length, '\0'));
        if (!CryptographicOperations.FixedTimeEquals(storedBytes, inputBytes))
        {
            await _unitOfWork.SaveChangesAsync(ct);
            var remaining = otp.MaxAttempts - otp.Attempts;
            return new OtpVerificationResult(false, "Invalid verification code", remaining);
        }

        // Mark as used
        otp.Invalidate();
        await _unitOfWork.SaveChangesAsync(ct);

        return new OtpVerificationResult(true);
    }

    /// <summary>
    /// Checks OTP validity WITHOUT consuming/invalidating it.
    /// Used for intermediate multi-step flows (e.g., verify → workspace picker → reset).
    /// </summary>
    public async Task<OtpVerificationResult> PeekOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        CancellationToken ct = default
    )
    {
        var otp = await _otpRepository.GetLatestValidAsync(email, (int)purpose, ct);

        if (otp is null)
            return new OtpVerificationResult(false, "No valid verification code found");

        if (otp.IsUsed)
            return new OtpVerificationResult(false, "Verification code has already been used");

        if (otp.ExpiresAt < DateTime.UtcNow)
            return new OtpVerificationResult(false, "Verification code has expired");

        if (otp.Attempts >= otp.MaxAttempts)
            return new OtpVerificationResult(false, "Maximum verification attempts exceeded", 0);

        var storedBytes = System.Text.Encoding.UTF8.GetBytes(otp.Code.PadRight(code.Length, '\0'));
        var inputBytes  = System.Text.Encoding.UTF8.GetBytes(code.PadRight(otp.Code.Length, '\0'));
        if (!CryptographicOperations.FixedTimeEquals(storedBytes, inputBytes))
        {
            // PeekOtpAsync counts wrong guesses but does NOT invalidate — only VerifyOtpAsync does.
            otp.Attempts++;
            await _unitOfWork.SaveChangesAsync(ct);
            var remaining = otp.MaxAttempts - otp.Attempts;
            return new OtpVerificationResult(false, "Invalid verification code", remaining);
        }

        // Valid peek — do NOT call otp.Invalidate() and do NOT increment Attempts.
        // Consumption happens in the final VerifyOtpAsync call.
        return new OtpVerificationResult(true);
    }

    public async Task<OtpSendCheckResult> CanSendOtpAsync(
        string email,
        OtpPurpose purpose,
        CancellationToken ct = default
    )
    {
        // CountRecentAsync filters by ExpiresAt > windowStart (no CreatedAt field on OtpCode).
        // Since ExpiresAt = createdAt + expiryMinutes, to get an exact ResendWindowMinutes
        // creation window we offset: windowStart = now - (ResendWindowMinutes - expiryMinutes).
        // Then: ExpiresAt > windowStart  ↔  createdAt + expiry > now - window + expiry
        //                                ↔  createdAt > now - ResendWindowMinutes  ✓
        var expiryMinutes = GetExpirationMinutes(purpose);
        var windowStart = DateTime.UtcNow.AddMinutes(-(_settings.ResendWindowMinutes - expiryMinutes));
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

    public async Task InvalidateAllOtpsAsync(
        string email,
        OtpPurpose purpose,
        CancellationToken ct = default
    )
    {
        await _otpRepository.InvalidateAllAsync(email, (int)purpose, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    private int GetExpirationMinutes(OtpPurpose purpose) =>
        purpose == OtpPurpose.PasswordReset
            ? _settings.PasswordResetExpirationMinutes
            : _settings.ExpirationMinutes;

    private static string GenerateCode(int length)
    {
        var code = new char[length];
        for (int i = 0; i < length; i++)
        {
            code[i] = (char)('0' + RandomNumberGenerator.GetInt32(10));
        }
        return new string(code);
    }
}
