using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Handler for VerifySignupOtpCommand.
/// Verifies the 6-digit OTP and issues a short-lived signed verification token
/// that proves email ownership. This token is required for the registration step.
/// </summary>
public sealed class VerifySignupOtpCommandHandler
    : IRequestHandler<VerifySignupOtpCommand, Result<SignupOtpVerificationResult>>
{
    private readonly IOtpService _otpService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<VerifySignupOtpCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifySignupOtpCommandHandler"/> class.
    /// </summary>
    public VerifySignupOtpCommandHandler(
        IOtpService otpService,
        IConfiguration configuration,
        ILogger<VerifySignupOtpCommandHandler> logger
    )
    {
        _otpService = otpService;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Handles the verify signup otp operation.
    /// </summary>
    public async Task<Result<SignupOtpVerificationResult>> Handle(
        VerifySignupOtpCommand request,
        CancellationToken ct
    )
    {
        var email = request.Email.Trim().ToLowerInvariant();

        // Verify OTP via the centralized service (handles constant-time compare,
        // attempt tracking, expiry, single-use enforcement)
        var result = await _otpService.VerifyOtpAsync(
            email,
            request.Code,
            OtpPurpose.SignupEmailVerification,
            ct
        );

        if (!result.IsValid)
        {
            _logger.LogWarning(
                "Signup OTP verification failed for email hash {EmailHash}. Remaining: {Remaining}",
                email.GetHashCode(),
                result.RemainingAttempts
            );

            return new SignupOtpVerificationResult(
                IsValid: false,
                VerificationToken: null,
                Error: "Invalid or expired verification code"
            );
        }

        var secret = _configuration["SignupSecurity:HmacKey"] ?? _configuration["Jwt:Secret"];
        if (string.IsNullOrEmpty(secret))
        {
            return Error.Problem(
                "signup_hmac_not_configured",
                "SignupSecurity:HmacKey or Jwt:Secret not configured"
            );
        }

        // Generate a signed verification token proving email ownership
        // Token format: base64url(email|timestamp|nonce|hmac)
        var token = GenerateVerificationToken(email, secret);

        _logger.LogInformation(
            "Signup OTP verified for email hash {EmailHash}",
            email.GetHashCode()
        );

        return new SignupOtpVerificationResult(
            IsValid: true,
            VerificationToken: token,
            Error: null
        );
    }

    /// <summary>
    /// Generate an HMAC-SHA256 signed token that proves email ownership.
    /// Token is valid for 15 minutes.
    /// Format: base64url(email|timestamp|nonce) + "." + base64url(hmac)
    /// </summary>
    private string GenerateVerificationToken(string email, string secret)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        var payload = $"{email}|{timestamp}|{nonce}";

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));

        var payloadBase64 = Convert
            .ToBase64String(Encoding.UTF8.GetBytes(payload))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var hashBase64 = Convert
            .ToBase64String(hash)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        return $"{payloadBase64}.{hashBase64}";
    }

    /// <summary>
    /// Verify a previously issued verification token.
    /// Checks HMAC signature, expiry (15 min), and email match.
    /// Used by RegisterTenantSelfServiceCommandHandler.
    /// </summary>
    public static bool ValidateVerificationToken(string token, string email, string jwtSecret) =>
        TryValidateAndExtractNonce(token, email, jwtSecret, out _);

    /// <summary>
    /// Verifies a previously issued verification token and outputs its single-use nonce.
    /// </summary>
    public static bool TryValidateAndExtractNonce(
        string token,
        string email,
        string jwtSecret,
        out string nonce
    )
    {
        nonce = string.Empty;
        try
        {
            var parts = token.Split('.');
            if (parts.Length != 2)
                return false;

            // Restore base64 padding
            var payloadBase64 = parts[0].Replace('-', '+').Replace('_', '/');
            payloadBase64 += (payloadBase64.Length % 4) switch
            {
                2 => "==",
                3 => "=",
                _ => "",
            };

            var hashBase64 = parts[1].Replace('-', '+').Replace('_', '/');
            hashBase64 += (hashBase64.Length % 4) switch
            {
                2 => "==",
                3 => "=",
                _ => "",
            };

            var payload = Encoding.UTF8.GetString(Convert.FromBase64String(payloadBase64));
            var expectedHash = Convert.FromBase64String(hashBase64);

            // Verify HMAC
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(jwtSecret));
            var actualHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));

            if (!CryptographicOperations.FixedTimeEquals(actualHash, expectedHash))
                return false;

            // Parse payload
            var segments = payload.Split('|');
            if (segments.Length != 3 || string.IsNullOrWhiteSpace(segments[2]))
                return false;

            var tokenEmail = segments[0];
            var timestamp = long.Parse(segments[1]);

            // Check email match
            if (!string.Equals(tokenEmail, email, StringComparison.OrdinalIgnoreCase))
                return false;

            // Check expiry (15 minutes)
            var tokenTime = DateTimeOffset.FromUnixTimeSeconds(timestamp);
            if (DateTimeOffset.UtcNow - tokenTime > TimeSpan.FromMinutes(15))
                return false;

            nonce = segments[2];
            return true;
        }
        catch
        {
            return false;
        }
    }
}
