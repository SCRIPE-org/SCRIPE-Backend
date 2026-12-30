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
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.User;

/// <summary>
/// Data-scope verification, authoritative transactional mutation + in-place session rotation,
/// and legacy fallback helpers for <see cref="ChangeUserPasswordCommandHandler"/>.
/// </summary>
public sealed partial class ChangeUserPasswordCommandHandler
{
    private async Task<Error?> ValidateDataScopeAsync(DomainUser user, CancellationToken ct)
    {
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.update",
            ct
        );
        if (accessibleTenantIds is null)
            return null;

        var userTenantIds = user
            .UserRoles.Where(ar => ar.TenantId.HasValue)
            .Select(ar => ar.TenantId.GetValueOrDefault())
            .ToList();

        if (userTenantIds.Count == 0 && accessibleTenantIds.Any())
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        if (
            userTenantIds.Count > 0
            && !userTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
        )
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        if (user.UserRoles.All(ar => !ar.TenantId.HasValue) && accessibleTenantIds.Any())
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        return null;
    }

    private async Task<Result<TokenResponse>> RotateWithAuthoritativeServicesAsync(
        DomainUser trackedUser,
        DomainUser userWithRoles,
        Guid? policyTenantId,
        ChangeUserPasswordCommand request,
        CancellationToken ct
    )
    {
        var validationContext = new PasswordValidationContext(
            TenantId: policyTenantId,
            Email: userWithRoles.Email,
            Username: userWithRoles.Username,
            FirstName: userWithRoles.FirstName,
            LastName: userWithRoles.LastName,
            TenantName: userWithRoles.Tenant?.Name,
            TenantCode: userWithRoles.Tenant?.Code
        );

        var candidateCheck = await _passwordMutationService!.ValidatePasswordCandidateAsync(
            PasswordPrincipalType.User,
            trackedUser.Id,
            trackedUser.PasswordHash,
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
                || candidate.UserId != trackedUser.Id
                || !candidate.IsActive
                || candidate.ImpersonatorUserId.HasValue
            )
            {
                return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
            }

            existingToken = candidate;
        }

        var txResult = await _unitOfWork.ExecuteInTransactionAsync(
            async txCt =>
            {
                var mutation = await _passwordMutationService.MutateUserPasswordAsync(
                    trackedUser,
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

                await _refreshTokenRepository.RevokeAllForUserAsync(
                    trackedUser.Id,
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

        _auditHubSubscriptions.RequestUserRevocation(trackedUser.Id);
        if (_sudoService is not null)
            await _sudoService.LockAsync(trackedUser.Id, ct);
        var auditDetail = JsonSerializer.Serialize(
            new
            {
                UserId = trackedUser.Id,
                Username = userWithRoles.Username,
                Method = "SelfChange",
            }
        );
        var displayName = $"{userWithRoles.FirstName} {userWithRoles.LastName}".Trim();
        var revokedAt = await _passwordMutationService.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.User,
            trackedUser.Id,
            userWithRoles.Email,
            string.IsNullOrWhiteSpace(displayName) ? userWithRoles.Username : displayName,
            userWithRoles.Username,
            PasswordMutationKind.SelfChange,
            markRevocationCache: true,
            sendNotificationEmail: true,
            auditDetailJson: auditDetail,
            ct: ct
        );

        await SendInAppRotationNotificationAsync(trackedUser.Id, ct);

        userWithRoles.MustChangePassword = false;
        userWithRoles.PasswordLastChanged = trackedUser.PasswordLastChanged;
        var session = await _sessionIssuerService!.IssueUserSessionAsync(
            new UserSessionIssueRequest(
                User: trackedUser,
                PreloadedUserWithRoles: userWithRoles,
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
        DomainUser user,
        Guid id,
        string newPassword,
        CancellationToken ct
    )
    {
        user.PasswordHash = _passwordHasher.Hash(newPassword);
        user.PasswordLastChanged = DateTime.UtcNow;
        user.MustChangePassword = false;

        await _refreshTokenRepository.RevokeAllForUserAsync(
            user.Id,
            "Password changed — all sessions revoked (OWASP V3.3.3)",
            ct
        );
        _logger.LogInformation(
            "All sessions revoked for user {UserId} after password change",
            id
        );

        user.Tenant = null;
        user.UserRoles = [];
        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(ct);
        _auditHubSubscriptions.RequestUserRevocation(user.Id);
        await _revocationCache.MarkRevokedAsync(user.Id, ct);
        if (_sudoService is not null)
            await _sudoService.LockAsync(user.Id, ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasswordChanged,
            JsonSerializer.Serialize(new { UserId = id, Username = user.Username }),
            ct
        );

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    user.Email,
                    "PasswordChanged",
                    new Dictionary<string, string>
                    {
                        { "UserName", user.FirstName ?? user.Username },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send user password-changed notification email");
        }

        await SendInAppRotationNotificationAsync(user.Id, ct);
        return new TokenResponse(string.Empty, string.Empty, DateTime.UtcNow);
    }

    private async Task SendInAppRotationNotificationAsync(Guid userId, CancellationToken ct)
    {
        if (_notificationService is null)
            return;
        try
        {
            await _notificationService.SendAsync(
                "Operational Password Rotated",
                "Your enterprise operational password was changed and all prior sessions were revoked.",
                NotificationType.Warning,
                NotificationTarget.User,
                userId: userId,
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
                "Post-commit password rotation notification failed for user {UserId}.",
                userId
            );
        }
    }
}
