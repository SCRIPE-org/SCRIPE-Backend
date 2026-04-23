using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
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
public sealed class ResendAccountSetupEmailCommandHandler : ICommandHandler<ResendAccountSetupEmailCommand>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IEmailQueue _emailQueue;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<ResendAccountSetupEmailCommandHandler> _logger;

    public ResendAccountSetupEmailCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        IEmailQueue emailQueue,
        IIdEncryptionService idEncryption,
        ITenantUrlResolver urlResolver,
        ILogger<ResendAccountSetupEmailCommandHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _emailQueue = emailQueue;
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

        Guid adminId;
        try
        {
            adminId = _idEncryption.Decrypt(request.AdminId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Invalid encrypted admin id payload in resend account setup flow.");
            return Result.Failure(
                Error.Validation(ErrorCodes.ValidationFailed, "Invalid admin ID"));
        }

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
        // Production: https://acme.nexora.com/setup-account?token=...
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

        // === QUEUE EMAIL ===
        var tenantName = admin.Tenant?.Name ?? "Your Organization";
        try
        {
            await _emailQueue.QueueEmailAsync(
                new EmailMessage(
                    To: admin.Email.Trim().ToLowerInvariant(),
                    Subject: "Account setup",
                    Body: string.Empty,
                    IsHtml: true,
                    TemplateName: "AccountSetup",
                    TemplateData: new Dictionary<string, string>
                    {
                        { "TenantName", tenantName },
                        { "Username", admin.Username },
                        { "SetupUrl", accountSetupUrl },
                        { "ExpiryHours", "24" },
                    }
                ),
                ct
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to queue account setup email to {Email}", admin.Email);
        }

        _logger.LogInformation(
            "Queued account setup email to {Email} for admin {AdminId}",
            admin.Email, adminId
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
