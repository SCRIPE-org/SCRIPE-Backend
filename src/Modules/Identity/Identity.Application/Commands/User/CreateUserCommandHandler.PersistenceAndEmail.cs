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

namespace Identity.Application.Commands.User;

/// <summary>
/// Partial implementation of <see cref="CreateUserCommandHandler"/>.
/// </summary>
public sealed partial class CreateUserCommandHandler
{
    /// <summary>
    /// Re-verifies tenant quota inside a transaction and persists the new user with roles and groups.
    /// </summary>
    private async Task<
        Result<(
            string EncryptedUserId,
            Identity.Domain.Entities.User User,
            string RawSetupToken
        )>
    > PersistUserInTransactionAsync(
        CreateUserCommand request,
        List<Guid> roleIds,
        List<Guid> groupIds,
        string username,
        CancellationToken ct
    )
    {
        Identity.Domain.Entities.User user = null!;
        string rawSetupToken = null!;

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<string>>(
            async (cancellationToken) =>
            {
                // 2. Re-check user quota inside the transaction
                if (request.TenantId.HasValue)
                {
                    var quotaResult = await _quotaService.CanCreateUserAsync(
                        request.TenantId.Value,
                        cancellationToken
                    );
                    if (quotaResult.IsFailure)
                    {
                        return Error.Validation(quotaResult.Error.Message);
                    }
                }

                // ===== CREATE USER (INVITATION-ONLY) =====
                // Generate an unknowable random password hash (blocks password login until setup).
                var randomPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
                var passwordHash = _passwordHasher.Hash(randomPassword);
                rawSetupToken = GenerateSecureToken();
                var setupTokenHash = HashToken(rawSetupToken);
                var setupTokenExpiry = DateTime.UtcNow.AddHours(24);

                user = new Identity.Domain.Entities.User
                {
                    Id = Guid.NewGuid(),
                    Username = username, // Already prefixed with tenant code
                    PasswordHash = passwordHash,
                    FirstName = request.FirstName,
                    LastName = request.LastName,
                    PhoneNumber = request.PhoneNumber,
                    Email = request.Email.Trim(),
                    Notes = request.Notes,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    TenantId = request.TenantId,
                    IsSuperUser = request.TenantId == null, // System user if no tenant
                    PasswordLastChanged = null,
                    IsAccountActivated = false,
                    MustChangePassword = false,
                    AccountSetupTokenHash = setupTokenHash,
                    AccountSetupTokenExpiry = setupTokenExpiry,
                };

                // ===== ASSIGN ALL ROLES =====

                foreach (var roleId in roleIds)
                {
                    user.UserRoles.Add(
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = user.Id,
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
                    user.UserGroupMemberships.Add(
                        new UserGroupMembership
                        {
                            Id = Guid.NewGuid(),
                            UserId = user.Id,
                            UserGroupId = groupId,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                        }
                    );
                }

                await _userRepository.AddAsync(user, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return _idEncryption.Encrypt(user.Id);
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult.Error;

        return (txResult.Value, user, rawSetupToken);
    }

    /// <summary>
    /// Resolves the account-setup URL in the active DI scope and enqueues the invitation email post-commit.
    /// </summary>
    private async Task QueueSetupEmailAsync(
        string email,
        string username,
        Guid userId,
        string rawSetupToken,
        Identity.Domain.Entities.Tenant? resolvedTenant,
        CancellationToken ct
    )
    {
        try
        {
            var normalizedEmail = email.Trim().ToLowerInvariant();
            var setupPath = $"setup-account#token={Uri.EscapeDataString(rawSetupToken)}";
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
                        Subject: "Set up your SCRIPE user account",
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
                "Queued account setup email for user {UserId} ({MaskedEmail})",
                userId,
                LogPiiMasker.MaskEmail(normalizedEmail)
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to queue account setup email for user {UserId}",
                userId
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
