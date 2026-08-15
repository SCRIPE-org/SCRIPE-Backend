using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Resends the account setup email to a tenant admin.
/// Generates a new token (invalidating the old one) and sends a fresh setup link.
/// Requires authentication — only a system admin or the tenant creator can trigger this.
/// </summary>
public sealed class ResendAccountSetupEmailCommandHandler : IRequestHandler<ResendAccountSetupEmailCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IEmailSender _emailSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<ResendAccountSetupEmailCommandHandler> _logger;

    public ResendAccountSetupEmailCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        IEmailSender emailSender,
        IIdEncryptionService idEncryption,
        ITenantUrlResolver urlResolver,
        ILogger<ResendAccountSetupEmailCommandHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _emailSender = emailSender;
        _idEncryption = idEncryption;
        _urlResolver = urlResolver;
        _logger = logger;
    }

    public async Task<Result> Handle(ResendAccountSetupEmailCommand request, CancellationToken ct)
    {
        // === DECRYPT AND VALIDATE ADMIN ID ===
        if (string.IsNullOrWhiteSpace(request.AdminId))
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.ValidationFailed, "Admin ID is required"));
        }

        var decryptedAdminId = _idEncryption.TryDecrypt(request.AdminId);
        if (decryptedAdminId is null)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.ValidationFailed, "Invalid admin ID"));
        }
        var adminId = decryptedAdminId.Value;

        // === LOAD ADMIN WITH TENANT ===
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        if (admin == null)
        {
            return Result.Failure(
                Error.NotFound(ErrorCodes.NotFound, "Admin not found"));
        }

        if (admin.IsAccountActivated)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.ValidationFailed, "Account is already activated"));
        }

        if (string.IsNullOrWhiteSpace(admin.Email))
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.ValidationFailed, "Admin does not have an email address"));
        }

        // === GENERATE NEW TOKEN (invalidates old one) ===
        var rawToken = GenerateSecureToken();
        var tokenHash = HashToken(rawToken);

        admin.AccountSetupTokenHash = tokenHash;
        admin.AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(24);

        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        // === BUILD SETUP URL (subdomain-aware: production vs dev) ===
        // Production: https://acme.scripe.org/setup-account?token=...
        // Dev: http://localhost:3000/setup-account?token=...&_tenant=ACME
        var setupPath = $"setup-account?token={Uri.EscapeDataString(rawToken)}";
        string accountSetupUrl;

        if (admin.TenantId.HasValue && admin.Tenant != null)
        {
            // Tenant admin — use tenant-specific URL
            accountSetupUrl = await _urlResolver.GetTenantUrlAsync(
                admin.TenantId.Value, admin.Tenant.Code, setupPath, ct);
        }
        else
        {
            // System admin — use platform root URL
            accountSetupUrl = _urlResolver.GetPlatformUrl(setupPath);
        }

        // === SEND EMAIL (fire-and-forget) ===
        var tenantName = admin.Tenant?.Name ?? "Your Organization";
        _ = Task.Run(async () =>
        {
            try
            {
                await _emailSender.ForRole(EmailSenderRole.Support).SendTemplatedEmailAsync(
                    admin.Email.Trim().ToLowerInvariant(),
                    "AccountSetup",
                    new Dictionary<string, string>
                    {
                        { "TenantName", tenantName },
                        { "Username", admin.Username },
                        { "SetupUrl", accountSetupUrl },
                        { "ExpiryHours", "24" },
                    },
                    CancellationToken.None
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to resend account setup email for admin {AdminId}", adminId);
            }
        }, CancellationToken.None);

        _logger.LogInformation(
            "Resent account setup email for admin {AdminId}",
            adminId
        );

        return Result.Success();
    }

    private static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
