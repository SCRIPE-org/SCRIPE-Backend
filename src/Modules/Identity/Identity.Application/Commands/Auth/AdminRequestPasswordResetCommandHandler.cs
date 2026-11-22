using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Sends password reset instructions to an Admin account.
/// Supports two delivery methods:
///   - "otp"        → 6-digit OTP code sent by email (default)
///   - "magic-link" → Passwordless link sent by email
///
/// Unlike RequestPasswordResetCommandHandler, this targets the Admins table —
/// admins are separate entities from users.
///
/// When TenantId is provided (encrypted), the admin lookup is scoped to that tenant only.
/// Anti-enumeration: always returns success regardless of whether admin exists.
/// </summary>
public sealed class AdminRequestPasswordResetCommandHandler
    : IRequestHandler<AdminRequestPasswordResetCommand, Result<OtpSendResponse>>
{
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IConfiguration _configuration;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILogger<AdminRequestPasswordResetCommandHandler> _logger;

    private static readonly TimeSpan MagicLinkTokenTtl = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminRequestPasswordResetCommandHandler"/> class.
    /// </summary>
    public AdminRequestPasswordResetCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IConfiguration configuration,
        IIdentityUnitOfWork unitOfWork,
        ILogger<AdminRequestPasswordResetCommandHandler> logger
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _configuration = configuration;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    /// <summary>
    /// Handles the admin request password reset operation.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        AdminRequestPasswordResetCommand request,
        CancellationToken ct
    )
    {
        // Resolve tenant scope — decrypt the encrypted tenantId if provided
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId == Guid.Empty)
                tenantId = null;
        }

        // Find admin by email — bypasses global tenant filter so tenant admins are visible
        // on anonymous requests (where CurrentTenantId is null and the normal filter would hide them).
        var admin = await _adminRepository.GetByEmailForPasswordResetAsync(
            request.Email,
            tenantId,
            ct
        );
        if (admin is null)
        {
            // Anti-enumeration: always return "sent" even if no account found
            return new OtpSendResponse(true, null, null);
        }

        // Rate limiting
        var canSend = await _otpService.CanSendOtpAsync(
            request.Email,
            OtpPurpose.PasswordReset,
            ct
        );
        if (!canSend.CanSend)
        {
            return new OtpSendResponse(false, canSend.Message, canSend.RetryAfterSeconds);
        }

        var method = request.Method?.ToLowerInvariant() ?? "otp";

        if (method == "magic-link")
        {
            // SF-OTP-URL: the "magic-link" method used to reuse the same 6-digit numeric
            // OtpPurpose.PasswordReset code the "otp" method emails for manual entry, embedded
            // straight in the URL. A 10^6 keyspace bearer credential in a URL leaks via browser
            // history, Referer headers, and any proxy/CDN access log — weaker than an actual
            // magic link. Mirror RequestMagicLinkLoginCommandHandler instead: a cryptographically
            // random 32-byte token, stored only as its SHA256 hash, single-use, 10-minute TTL.
            // This never touches the shared OtpCode table — other purposes (2FA, phone login)
            // still get the short human-typeable code untouched.
            var rawBytes = RandomNumberGenerator.GetBytes(32);
            var rawToken = Convert
                .ToBase64String(rawBytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');

            var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

            // This method makes no OtpCode row of its own, so CanSendOtpAsync's recentCount
            // (which counts OtpCode rows) would never see magic-link sends and the per-email
            // throttle above would silently stop applying to this delivery method — the only
            // remaining backstop would be the per-IP rate limiter, which a distributed sender
            // (multiple IPs) sails past. GenerateOtpAsync's own code is never emailed or checked
            // here; it exists solely so this send counts toward the same window as the "otp"
            // method, keeping one shared throttle across both delivery methods for this email.
            _ = await _otpService.GenerateOtpAsync(
                null,
                admin.Id,
                request.Email,
                null,
                OtpPurpose.PasswordReset,
                ct
            );

            // GetByEmailForPasswordResetAsync returns a tracked entity (see its doc comment) —
            // safe to mutate and persist directly via the unit of work, same as GetAllByEmailForPasswordResetAsync
            // is used for tracked writes elsewhere in the sibling reset handlers.
            admin.PasswordResetTokenHash = tokenHash;
            admin.PasswordResetTokenExpiry = DateTime.UtcNow.Add(MagicLinkTokenTtl);
            await _unitOfWork.SaveChangesAsync(ct);

            // Build reset link. Query param renamed "otp" -> "token" so the raw magic-link
            // token can never be confused with the shared, human-typeable OTP code. Verified
            // against ResetPasswordView.tsx: it already reads "?token=" as a fallback param
            // ("otp = searchParams.get('otp') || token"), so this needs no frontend change for
            // the URL itself — see this handler's summary for the one gap that DOES remain
            // (the intermediate peek-verify step still validates against the OTP table only).
            var baseUrl =
                _configuration["App:FrontendUrl"]?.TrimEnd('/') ?? "https://admin.scripe.org";
            var encodedEmail = Uri.EscapeDataString(request.Email);
            var resetLink = $"{baseUrl}/reset-password?token={rawToken}&email={encodedEmail}";

            try
            {
                await _emailSender
                    .ForRole(EmailSenderRole.Auth)
                    .SendTemplatedEmailAsync(
                        request.Email,
                        "PasswordResetMagicLink",
                        new Dictionary<string, string>
                        {
                            { "ResetLink", resetLink },
                            { "UserName", admin.FirstName ?? admin.Username },
                            { "ExpiresInMinutes", "10" },
                        },
                        ct
                    );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send admin password reset magic-link email");
            }
        }
        else
        {
            // Default: OTP code
            var code = await _otpService.GenerateOtpAsync(
                null, // userId — null because this is an Admin, not a User
                admin.Id, // adminId
                request.Email,
                null,
                OtpPurpose.PasswordReset,
                ct
            );

            try
            {
                await _emailSender
                    .ForRole(EmailSenderRole.Auth)
                    .SendTemplatedEmailAsync(
                        request.Email,
                        "PasswordReset",
                        new Dictionary<string, string>
                        {
                            { "Code", code },
                            { "UserName", admin.FirstName ?? admin.Username },
                        },
                        ct
                    );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send admin password reset OTP email");
            }
        }

        return new OtpSendResponse(true, null, null);
    }
}
