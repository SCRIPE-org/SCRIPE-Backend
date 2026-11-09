using System.Security.Cryptography;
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
/// OTP service implementation.
/// </summary>
public sealed class OtpService : IOtpService
{
    private readonly IOtpCodeRepository _otpRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly VerificationSettings _settings;
    private readonly byte[] _codeVerifierKey;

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
            throw new InvalidOperationException(
                "Verification:VerifierKey must be configured with at least 32 characters before OTP verification can be used."
            );

        _codeVerifierKey = Encoding.UTF8.GetBytes(_settings.VerifierKey);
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

        // Store a keyed, truncated verifier instead of the short numeric code. The version
        // marker and 54-bit tag fit the existing 10-character database column.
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

    public Task<OtpVerificationResult> VerifyOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        CancellationToken ct = default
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
                {
                    return new OtpVerificationResult(false, "No valid verification code found");
                }

                if (otp.IsUsed)
                {
                    return new OtpVerificationResult(
                        false,
                        "Verification code has already been used"
                    );
                }

                var now = DateTime.UtcNow;
                if (otp.ExpiresAt <= now)
                {
                    return new OtpVerificationResult(false, "Verification code has expired");
                }

                if (otp.Attempts >= otp.MaxAttempts)
                {
                    return new OtpVerificationResult(
                        false,
                        "Maximum verification attempts exceeded",
                        0
                    );
                }

                var matches = await MatchesCodeAsync(otp, code, transactionCt);

                if (!matches)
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

                // Consume through one conditional database update so concurrent valid requests
                // cannot both accept the same one-time code.
                if (
                    !await _otpRepository.TryConsumeAsync(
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

    /// <summary>
    /// Checks OTP validity WITHOUT consuming/invalidating it.
    /// Used for intermediate multi-step flows (e.g., verify → workspace picker → reset).
    /// </summary>
    public Task<OtpVerificationResult> PeekOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        CancellationToken ct = default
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

                if (!await MatchesCodeAsync(otp, code, transactionCt))
                {
                    // PeekOtpAsync counts wrong guesses but does NOT invalidate — only VerifyOtpAsync does.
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

                // Valid peek — do NOT call otp.Invalidate() and do NOT increment Attempts.
                // Consumption happens in the final VerifyOtpAsync call.
                return new OtpVerificationResult(true);
            },
            ct
        );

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

    private async Task<bool> MatchesCodeAsync(OtpCode otp, string code, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(code) || code.Length > 10)
            return false;

        if (otp.Code.StartsWith('A'))
        {
            if (otp.Code.Length != 10)
                return false;

            var expectedBytes = Encoding.UTF8.GetBytes(otp.Code);
            var providedBytes = Encoding.UTF8.GetBytes(CreateCodeVerifier(otp, code));
            return CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
        }

        if (otp.Code.StartsWith('v'))
            return false;

        // Accept pre-upgrade rows only until their existing expiry. Newly generated rows always
        // use the keyed verifier above. Hashing both sides also keeps the comparison length fixed
        // for legacy codes of the configured 4–10 digit lengths.
        if (
            otp.Code.Length is < 4 or > 10
            || otp.Code.Any(character => character is < '0' or > '9')
        )
            return false;

        var storedDigest = SHA256.HashData(Encoding.UTF8.GetBytes(otp.Code));
        var inputDigest = SHA256.HashData(Encoding.UTF8.GetBytes(code));
        return otp.Code.Length == code.Length
            && CryptographicOperations.FixedTimeEquals(storedDigest, inputDigest);
    }

    private string CreateCodeVerifier(OtpCode otp, string code)
    {
        var digest = HMACSHA256.HashData(
            _codeVerifierKey,
            Encoding.UTF8.GetBytes(CreateVerifierPayload(otp, code))
        );
        var encoded = Convert
            .ToBase64String(digest.AsSpan(0, 7))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        // Seven bytes encode to ten Base64URL characters; retain nine (54 bits) plus the
        // one-character algorithm marker, matching the existing nvarchar(10) column.
        return $"A{encoded[..9]}";
    }

    private static string CreateVerifierPayload(OtpCode otp, string code) =>
        $"{otp.Id:N}|{otp.Purpose}|{otp.Email.Length}:{otp.Email}|{code}";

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
