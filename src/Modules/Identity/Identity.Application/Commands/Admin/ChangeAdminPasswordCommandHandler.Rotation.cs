using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.Extensions.Logging;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Data-scope verification, authoritative transactional mutation + in-place session rotation,
/// and legacy fallback helpers for <see cref="ChangeAdminPasswordCommandHandler"/>.
/// </summary>
public sealed partial class ChangeAdminPasswordCommandHandler
{
    private async Task<Error?> ValidateDataScopeAsync(AdminEntity admin, CancellationToken ct)
    {
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.update",
            ct
        );
        if (accessibleTenantIds is null)
            return null;

        var adminTenantIds = admin
            .AdminRoles.Where(ar => ar.TenantId.HasValue)
            .Select(ar => ar.TenantId.GetValueOrDefault())
            .ToList();

        if (adminTenantIds.Count == 0 && accessibleTenantIds.Any())
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        if (
            adminTenantIds.Count > 0
            && !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
        )
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        if (admin.AdminRoles.All(ar => !ar.TenantId.HasValue) && accessibleTenantIds.Any())
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        return null;
    }

    private async Task<Result<TokenResponse>> RotateWithAuthoritativeServicesAsync(
        AdminEntity trackedAdmin,
        AdminEntity adminWithRoles,
        Guid? policyTenantId,
        ChangeAdminPasswordCommand request,
        CancellationToken ct
    )
    {
        var validationContext = new PasswordValidationContext(
            TenantId: policyTenantId,
            Email: adminWithRoles.Email,
            Username: adminWithRoles.Username,
            FirstName: adminWithRoles.FirstName,
            LastName: adminWithRoles.LastName,
            TenantName: adminWithRoles.Tenant?.Name,
            TenantCode: adminWithRoles.Tenant?.Code
        );

        var candidateCheck = await _passwordMutationService!.ValidatePasswordCandidateAsync(
            PasswordPrincipalType.Admin,
            trackedAdmin.Id,
            trackedAdmin.PasswordHash,
            request.NewPassword,
            policyTenantId,
            validationContext,
            checkCurrentAndHistory: true,
            ct
        );
        if (candidateCheck.IsFailure)
            return candidateCheck.Error;

        RefreshToken? existingToken = null;
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            var candidate = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);
            if (
                candidate is null
                || candidate.AdminId != trackedAdmin.Id
                || !candidate.IsActive
                || candidate.ImpersonatorAdminId.HasValue
            )
            {
                return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
            }

            existingToken = candidate;
        }

        var txResult = await _unitOfWork.ExecuteInTransactionAsync(
            async txCt =>
            {
                var mutation = await _passwordMutationService.MutateAdminPasswordAsync(
                    trackedAdmin,
                    request.NewPassword,
                    new PasswordMutationOptions(
                        Kind: PasswordMutationKind.SelfChange,
                        RevokeAllSessions: false,
                        MarkRevocationCache: false,
                        SendNotificationEmail: false,
                        CommitUnitOfWork: false,
                        RecordHistory: true,
                        ValidationContext: validationContext
                    ),
                    txCt
                );
                if (mutation.IsFailure)
                    return Result.Failure(mutation.Error);

                if (existingToken is not null)
                {
                    var revoked = await _refreshTokenRepository.TryRevokeAsync(
                        existingToken.Id,
                        "Replaced by password change",
                        ct: txCt
                    );
                    if (!revoked)
                    {
                        return Result.Failure(
                            Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"])
                        );
                    }
                }

                await _refreshTokenRepository.RevokeAllForAdminAsync(
                    trackedAdmin.Id,
                    "Password changed — sibling sessions revoked (OWASP V3.3.3)",
                    txCt
                );
                await _unitOfWork.SaveChangesAsync(txCt);
                return Result.Success();
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult.Error;

        _auditHubSubscriptions.RequestAdminRevocation(trackedAdmin.Id);
        if (_sudoService is not null)
            await _sudoService.LockAsync(trackedAdmin.Id, ct);
        var auditDetail = JsonSerializer.Serialize(
            new
            {
                AdminId = trackedAdmin.Id,
                Username = adminWithRoles.Username,
                Method = "SelfChange",
            }
        );
        var displayName = $"{adminWithRoles.FirstName} {adminWithRoles.LastName}".Trim();
        var revokedAt = await _passwordMutationService.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.Admin,
            trackedAdmin.Id,
            adminWithRoles.Email,
            string.IsNullOrWhiteSpace(displayName) ? adminWithRoles.Username : displayName,
            adminWithRoles.Username,
            PasswordMutationKind.SelfChange,
            markRevocationCache: true,
            sendNotificationEmail: true,
            auditDetailJson: auditDetail,
            ct: ct
        );

        await SendInAppRotationNotificationAsync(trackedAdmin.Id, ct);

        adminWithRoles.MustChangePassword = false;
        adminWithRoles.PasswordLastChanged = trackedAdmin.PasswordLastChanged;
        var session = await _sessionIssuerService!.IssueAdminSessionAsync(
            new AdminSessionIssueRequest(
                Admin: trackedAdmin,
                PreloadedAdminWithRoles: adminWithRoles,
                StaySignedIn: existingToken?.StaySignedIn ?? false,
                DeviceInfo: request.DeviceInfo ?? existingToken?.DeviceInfo,
                IpAddress: request.IpAddress ?? existingToken?.IpAddress,
                IssuedAtUtc: (revokedAt ?? DateTimeOffset.UtcNow).AddMilliseconds(5),
                CheckPasswordExpiry: false,
                EnforceConcurrentSessionLimit: true,
                CommitUnitOfWork: true,
                ForceMustChangePasswordFalse: true,
                RecordLoginActivity: false,
                PolicyTenantIdOverride: policyTenantId,
                AbsoluteExpiresAtOverride: existingToken?.AbsoluteExpiresAt
            ),
            ct
        );

        return session.IsFailure ? session.Error : session.Value.Tokens;
    }

    private async Task<Result<TokenResponse>> RotateLegacyFallbackAsync(
        AdminEntity admin,
        Guid id,
        string newPassword,
        CancellationToken ct
    )
    {
        admin.PasswordHash = _passwordHasher.Hash(newPassword);
        admin.PasswordLastChanged = DateTime.UtcNow;
        admin.MustChangePassword = false;

        await _refreshTokenRepository.RevokeAllForAdminAsync(
            admin.Id,
            "Password changed — all sessions revoked (OWASP V3.3.3)",
            ct
        );
        _logger.LogInformation(
            "All sessions revoked for admin {AdminId} after password change",
            id
        );

        admin.Tenant = null;
        admin.AdminRoles = [];
        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);
        _auditHubSubscriptions.RequestAdminRevocation(admin.Id);
        await _revocationCache.MarkRevokedAsync(admin.Id, ct);
        if (_sudoService is not null)
            await _sudoService.LockAsync(admin.Id, ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasswordChanged,
            JsonSerializer.Serialize(new { AdminId = id, Username = admin.Username }),
            ct
        );

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    admin.Email,
                    "PasswordChanged",
                    new Dictionary<string, string>
                    {
                        { "UserName", admin.FirstName ?? admin.Username },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send admin password-changed notification email");
        }

        await SendInAppRotationNotificationAsync(admin.Id, ct);
        return new TokenResponse(string.Empty, string.Empty, DateTime.UtcNow);
    }

    private async Task SendInAppRotationNotificationAsync(Guid adminId, CancellationToken ct)
    {
        if (_notificationService is null)
            return;
        try
        {
            await _notificationService.SendAsync(
                "Administrative Password Rotated",
                "Your enterprise administrative password was changed and all prior sessions were revoked.",
                NotificationType.Warning,
                NotificationTarget.User,
                userId: adminId,
                tenantId: _currentUser.TenantId,
                category: NotificationCategory.Security,
                actionUrl: "/account/security",
                ct: ct
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Post-commit password rotation notification failed for admin {AdminId}.",
                adminId
            );
        }
    }
}
