using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Generates a cryptographically random magic-link token, stores its SHA256 hash on
/// the Admin entity (10-minute TTL), and sends the sign-in link via email.
///
/// Security invariants (security-policy.md §3):
///   - Enumeration-safe: always returns success whether or not the email exists.
///   - Token = 32 bytes from RandomNumberGenerator → URL-safe base64 (43 chars).
///   - Only the SHA256 hash is stored — raw token is NEVER persisted.
///   - A new request invalidates any previous pending token (latest wins).
/// </summary>
public sealed class RequestMagicLinkLoginCommandHandler
    : IRequestHandler<RequestMagicLinkLoginCommand, Result<MagicLinkRequestResult>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IEmailSender _emailSender;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<RequestMagicLinkLoginCommandHandler> _logger;

    private static readonly TimeSpan TokenTtl = TimeSpan.FromMinutes(10);

    public RequestMagicLinkLoginCommandHandler(
        IAdminRepository adminRepository,
        IEmailSender emailSender,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILogger<RequestMagicLinkLoginCommandHandler> logger)
    {
        _adminRepository = adminRepository;
        _emailSender = emailSender;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    public async Task<Result<MagicLinkRequestResult>> Handle(
        RequestMagicLinkLoginCommand request,
        CancellationToken ct)
    {
        // Resolve tenantId if provided (encrypted ID)
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            tenantId = _idEncryption.Decrypt(request.TenantId);
            if (tenantId == Guid.Empty) tenantId = null;
        }

        // Look up admin — suppress existence on failure (enumeration-safe)
        var admin = await _adminRepository.GetByEmailAsync(
            request.Email.Trim().ToLowerInvariant(),
            tenantId,
            ct);

        if (admin is null || !admin.IsActive || !admin.IsAccountActivated)
        {
            // Return generic success to prevent email enumeration
            return new MagicLinkRequestResult(Sent: true);
        }

        // Generate 32-byte cryptographically random token → URL-safe base64 (43 chars)
        var rawBytes = RandomNumberGenerator.GetBytes(32);
        var rawToken = Convert.ToBase64String(rawBytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        // Persist only the SHA256 hash
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

        admin.MagicLinkTokenHash = hash;
        admin.MagicLinkTokenExpiry = DateTime.UtcNow.Add(TokenTtl);

        await _unitOfWork.SaveChangesAsync(ct);

        // Send the magic-link email (fire-and-forget on failure — never expose send errors)
        try
        {
            await _emailSender.SendTemplatedEmailAsync(
                request.Email,
                "MagicLinkLogin",
                new Dictionary<string, string>
                {
                    { "Token", rawToken },
                    { "UserName", admin.FirstName ?? admin.Username },
                    { "ExpiryMinutes", TokenTtl.TotalMinutes.ToString("0") },
                },
                ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send magic-link email to {Email}", request.Email);
        }

        return new MagicLinkRequestResult(Sent: true);
    }
}
