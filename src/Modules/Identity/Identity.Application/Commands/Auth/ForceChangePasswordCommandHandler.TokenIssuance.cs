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
        Identity.Domain.Entities.Admin admin,
        Identity.Domain.Entities.Admin adminWithRoles,
        Guid? policyTenantId,
        ForceChangePasswordCommand request,
        CancellationToken ct
    )
    {
        RefreshToken? existingToken = null;
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            var candidate = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);
            if (candidate?.ImpersonatorAdminId is not null)
            {
                return Error.Forbidden(
                    ErrorCodes.ImpersonationWriteForbidden,
                    _l["auth.impersonationWriteForbidden"]
                );
            }

            if (candidate is null || candidate.AdminId != admin.Id || !candidate.IsActive)
            {
                return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
            }

            existingToken = candidate;
        }

        if (_passwordMutationService is not null && _sessionIssuerService is not null)
        {
            return await RotateWithAuthoritativeServicesAsync(
                admin,
                adminWithRoles,
                policyTenantId,
                existingToken,
                request,
                ct
            );
        }

        return await RotateLegacyFallbackAsync(
            admin,
            adminWithRoles,
            policyTenantId,
            existingToken,
            request,
            ct
        );
    }

    private async Task<Result<TokenResponse>> RotateWithAuthoritativeServicesAsync(
        Identity.Domain.Entities.Admin admin,
        Identity.Domain.Entities.Admin adminWithRoles,
        Guid? policyTenantId,
        RefreshToken? existingToken,
        ForceChangePasswordCommand request,
        CancellationToken ct
    )
    {
        var validationContext = new PasswordValidationContext(
            TenantId: policyTenantId,
            Email: admin.Email,
            Username: admin.Username,
            FirstName: admin.FirstName,
            LastName: admin.LastName,
            TenantName: adminWithRoles.Tenant?.Name,
            TenantCode: adminWithRoles.Tenant?.Code
        );

        var candidateCheck = await _passwordMutationService!.ValidatePasswordCandidateAsync(
            PasswordPrincipalType.Admin,
            admin.Id,
            admin.PasswordHash,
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
                var mutation = await _passwordMutationService.MutateAdminPasswordAsync(
                    admin,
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

                await _refreshTokenRepository.RevokeAllForAdminAsync(
                    admin.Id,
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
                AdminId = admin.Id,
                Username = admin.Username,
                Method = "ForceChangePassword",
            }
        );
        var displayName = $"{admin.FirstName} {admin.LastName}".Trim();
        var revokedAt = await _passwordMutationService.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.Admin,
            admin.Id,
            admin.Email,
            string.IsNullOrWhiteSpace(displayName) ? admin.Username : displayName,
            admin.Username,
            PasswordMutationKind.ForceChange,
            markRevocationCache: true,
            sendNotificationEmail: true,
            auditDetailJson: auditDetail,
            ct: ct
        );

        var issuedAtOffset = (revokedAt ?? DateTimeOffset.UtcNow).AddMilliseconds(5);
        adminWithRoles.MustChangePassword = false;
        adminWithRoles.PasswordLastChanged = admin.PasswordLastChanged;

        var session = await _sessionIssuerService!.IssueAdminSessionAsync(
            new AdminSessionIssueRequest(
                Admin: admin,
                PreloadedAdminWithRoles: adminWithRoles,
                StaySignedIn: existingToken?.StaySignedIn ?? false,
                DeviceInfo: request.DeviceInfo ?? existingToken?.DeviceInfo,
                IpAddress: request.IpAddress ?? existingToken?.IpAddress,
                ReplaceRefreshToken: null,
                EnforceMfaChallenge: false,
                ImpersonatorAdminId: null,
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
            "Admin {AdminId} completed forced first-login password change in active session",
            admin.Id
        );

        return session.Value.Tokens;
    }
}
