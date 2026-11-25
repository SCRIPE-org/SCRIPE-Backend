using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Partial implementation of <see cref="CreateAdminCommandHandler"/>.
/// </summary>
public sealed partial class CreateAdminCommandHandler
{
    /// <summary>
    /// Re-verifies tenant quota inside a transaction and persists the new admin with roles and groups.
    /// </summary>
    private async Task<
        Result<(
            string EncryptedAdminId,
            Identity.Domain.Entities.Admin Admin,
            string? RawSetupToken
        )>
    > PersistAdminInTransactionAsync(
        CreateAdminCommand request,
        List<Guid> roleIds,
        List<Guid> groupIds,
        string username,
        CancellationToken ct
    )
    {
        Identity.Domain.Entities.Admin admin = null!;
        string? rawSetupToken = null;

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<string>>(
            async (cancellationToken) =>
            {
                // 2. Re-check admin quota inside the transaction
                if (request.TenantId.HasValue)
                {
                    var quotaResult = await _quotaService.CanCreateAdminAsync(
                        request.TenantId.Value,
                        cancellationToken
                    );
                    if (quotaResult.IsFailure)
                    {
                        return Error.Validation(quotaResult.Error.Message);
                    }
                }

                // ===== CREATE ADMIN =====

                // Determine password hash and activation state based on mode
                string passwordHash;
                bool isAccountActivated;
                bool mustChangePassword;
                string? setupTokenHash = null;
                DateTime? setupTokenExpiry = null;

                if (request.SendSetupEmail)
                {
                    // === EMAIL INVITATION MODE ===
                    // Generate unknowable password (blocks login until account setup)
                    var randomPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
                    passwordHash = _passwordHasher.Hash(randomPassword);
                    isAccountActivated = false;
                    mustChangePassword = false; // They'll set their own password via setup link

                    // Generate setup token
                    rawSetupToken = GenerateSecureToken();
                    setupTokenHash = HashToken(rawSetupToken);
                    setupTokenExpiry = DateTime.UtcNow.AddHours(24);
                }
                else
                {
                    // === MANUAL PASSWORD MODE ===
                    passwordHash = _passwordHasher.Hash(request.Password!);
                    isAccountActivated = true;
                    mustChangePassword = request.MustChangePassword;
                }

                admin = new Identity.Domain.Entities.Admin
                {
                    Id = Guid.NewGuid(),
                    Username = username, // Already prefixed with tenant code
                    PasswordHash = passwordHash,
                    FirstName = request.FirstName,
                    LastName = request.LastName,
                    PhoneNumber = request.PhoneNumber,
                    Email = request.Email?.Trim() ?? string.Empty,
                    Notes = request.Notes,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    TenantId = request.TenantId,
                    IsSuperAdmin = request.TenantId == null, // System admin if no tenant
                    PasswordLastChanged = request.SendSetupEmail ? null : DateTime.UtcNow,
                    IsAccountActivated = isAccountActivated,
                    MustChangePassword = mustChangePassword,
                    AccountSetupTokenHash = setupTokenHash,
                    AccountSetupTokenExpiry = setupTokenExpiry,
                };

                // ===== ASSIGN ALL ROLES =====

                foreach (var roleId in roleIds)
                {
                    admin.AdminRoles.Add(
                        new AdminRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = admin.Id,
                            RoleId = roleId,
                            TenantId = request.TenantId, // Critical: scopes the role to the tenant
                            InheritToChildren = true,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                        }
                    );
                }

                // ===== ASSIGN ALL GROUPS =====
                foreach (var groupId in groupIds)
                {
                    admin.AdminUserGroups.Add(
                        new AdminUserGroup
                        {
                            Id = Guid.NewGuid(),
                            AdminId = admin.Id,
                            UserGroupId = groupId,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                        }
                    );
                }

                await _adminRepository.AddAsync(admin, cancellationToken);
                if (!request.SendSetupEmail)
                {
                    await _passwordMutationService.RecordInitialPasswordHistoryAsync(
                        PasswordPrincipalType.Admin,
                        admin.Id,
                        passwordHash,
                        request.TenantId,
                        cancellationToken
                    );
                }
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return _idEncryption.Encrypt(admin.Id);
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult.Error;

        return (txResult.Value, admin, rawSetupToken);
    }

    /// <summary>
    /// Resolves the account-setup URL in the active DI scope and enqueues the invitation email post-commit.
    /// </summary>
    private async Task QueueSetupEmailAsync(
        string email,
        string username,
        Guid adminId,
        string rawSetupToken,
        Identity.Domain.Entities.Tenant? resolvedTenant,
        CancellationToken ct
    )
    {
        try
        {
            var normalizedEmail = email.Trim().ToLowerInvariant();
            var setupPath = $"setup-account?token={Uri.EscapeDataString(rawSetupToken)}";
            var accountSetupUrl =
                resolvedTenant != null
                    ? await _urlResolver.GetTenantUrlAsync(
                        resolvedTenant.Id,
                        resolvedTenant.Code,
                        setupPath,
                        ct
                    )
                    : _urlResolver.GetPlatformUrl(setupPath);

            var tenantName = resolvedTenant?.Name ?? "SCRIPE Platform";
            var templateData = new Dictionary<string, string>
            {
                { "TenantName", tenantName },
                { "Username", username },
                { "SetupUrl", accountSetupUrl },
                { "ExpiryHours", "24" },
            };

            if (_emailQueue != null)
            {
                await _emailQueue.QueueEmailAsync(
                    new EmailMessage(
                        To: normalizedEmail,
                        Subject: "Set up your SCRIPE admin account",
                        Body: string.Empty,
                        TemplateName: "AccountSetup",
                        TemplateData: templateData,
                        SenderRole: EmailSenderRole.Support
                    ),
                    ct
                );
            }
            else
            {
                await _emailSender
                    .ForRole(EmailSenderRole.Support)
                    .SendTemplatedEmailAsync(normalizedEmail, "AccountSetup", templateData, ct);
            }

            _logger.LogInformation(
                "Queued account setup email for admin {AdminId} ({MaskedEmail})",
                adminId,
                LogPiiMasker.MaskEmail(normalizedEmail)
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to queue account setup email for admin {AdminId}",
                adminId
            );
        }
    }

    private static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
