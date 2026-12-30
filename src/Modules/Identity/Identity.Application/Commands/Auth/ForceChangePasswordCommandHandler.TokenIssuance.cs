using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Token issuance and in-session refresh rotation half of <see cref="ForceChangePasswordCommandHandler"/>.
/// </summary>
public sealed partial class ForceChangePasswordCommandHandler
{
    private async Task<Result<TokenResponse>> RotateSessionAndIssueTokensAsync(
        Identity.Domain.Entities.User user,
        Identity.Domain.Entities.User userWithRoles,
        Guid? policyTenantId,
        ForceChangePasswordCommand request,
        CancellationToken ct
    )
    {
        RefreshToken? existingToken = null;
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            var candidate = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);
            if (candidate?.ImpersonatorUserId is not null)
            {
                return Error.Forbidden(
                    ErrorCodes.ImpersonationWriteForbidden,
                    _l["auth.impersonationWriteForbidden"]
                );
            }

            if (candidate is null || candidate.UserId != user.Id || !candidate.IsActive)
            {
                return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
            }

            existingToken = candidate;
        }

        if (_passwordMutationService is not null && _sessionIssuerService is not null)
        {
            return await RotateWithAuthoritativeServicesAsync(
                user,
                userWithRoles,
                policyTenantId,
                existingToken,
                request,
                ct
            );
        }

        return await RotateLegacyFallbackAsync(
            user,
            userWithRoles,
            policyTenantId,
            existingToken,
            request,
            ct
        );
    }

    private async Task<Result<TokenResponse>> RotateWithAuthoritativeServicesAsync(
        Identity.Domain.Entities.User user,
        Identity.Domain.Entities.User userWithRoles,
        Guid? policyTenantId,
        RefreshToken? existingToken,
        ForceChangePasswordCommand request,
        CancellationToken ct
    )
    {
        var validationContext = new PasswordValidationContext(
            TenantId: policyTenantId,
            Email: user.Email,
            Username: user.Username,
            FirstName: user.FirstName,
            LastName: user.LastName,
            TenantName: userWithRoles.Tenant?.Name,
            TenantCode: userWithRoles.Tenant?.Code
        );

        var candidateCheck = await _passwordMutationService!.ValidatePasswordCandidateAsync(
            PasswordPrincipalType.User,
            user.Id,
            user.PasswordHash,
            request.NewPassword,
            policyTenantId,
            validationContext,
            checkCurrentAndHistory: true,
            ct
        );
        if (candidateCheck.IsFailure)
        {
            return candidateCheck.Error;
        }

        var txResult = await _unitOfWork.ExecuteInTransactionAsync(
            async txCt =>
            {
                var mutation = await _passwordMutationService.MutateUserPasswordAsync(
                    user,
                    request.NewPassword,
                    new PasswordMutationOptions(
                        Kind: PasswordMutationKind.ForceChange,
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
                {
                    return Result.Failure(mutation.Error);
                }

                if (existingToken is not null)
                {
                    var revoked = await _refreshTokenRepository.TryRevokeAsync(
                        existingToken.Id,
                        "Replaced by forced first-login password change",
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
                    user.Id,
                    "Password changed on forced first login",
                    txCt
                );
                await _unitOfWork.SaveChangesAsync(txCt);
                return Result.Success();
            },
            ct
        );

        if (txResult.IsFailure)
        {
            return Result.Failure<TokenResponse>(txResult.Error);
        }

        var auditDetail = JsonSerializer.Serialize(
            new
            {
                UserId = user.Id,
                Username = user.Username,
                Method = "ForceChangePassword",
            }
        );
        var displayName = $"{user.FirstName} {user.LastName}".Trim();
        var revokedAt = await _passwordMutationService.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.User,
            user.Id,
            user.Email,
            string.IsNullOrWhiteSpace(displayName) ? user.Username : displayName,
            user.Username,
            PasswordMutationKind.ForceChange,
            markRevocationCache: true,
            sendNotificationEmail: true,
            auditDetailJson: auditDetail,
            ct: ct
        );

        var issuedAtOffset = (revokedAt ?? DateTimeOffset.UtcNow).AddMilliseconds(5);
        userWithRoles.MustChangePassword = false;
        userWithRoles.PasswordLastChanged = user.PasswordLastChanged;

        var session = await _sessionIssuerService!.IssueUserSessionAsync(
            new UserSessionIssueRequest(
                User: user,
                PreloadedUserWithRoles: userWithRoles,
                StaySignedIn: existingToken?.StaySignedIn ?? false,
                DeviceInfo: request.DeviceInfo ?? existingToken?.DeviceInfo,
                IpAddress: request.IpAddress ?? existingToken?.IpAddress,
                ReplaceRefreshToken: null,
                EnforceMfaChallenge: false,
                ImpersonatorUserId: null,
                IssuedAtUtc: issuedAtOffset,
                CheckPasswordExpiry: false,
                EnforceConcurrentSessionLimit: false,
                CommitUnitOfWork: true,
                ForceMustChangePasswordFalse: true,
                PolicyTenantIdOverride: policyTenantId
            ),
            ct
        );
        if (session.IsFailure)
        {
            return session.Error;
        }

        _logger.LogInformation(
            "User {UserId} completed forced first-login password change in active session",
            user.Id
        );

        return session.Value.Tokens;
    }
}
