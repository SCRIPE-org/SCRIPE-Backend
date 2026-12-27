using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Shared transactional password mutation and in-place session rotation helper for
/// <see cref="ChangeCustomerAccountPasswordCommandHandler"/> and <see cref="ForceCustomerAccountChangePasswordCommandHandler"/>.
/// </summary>
internal static class CustomerAccountPasswordRotationHelper
{
    public static Error? ValidateCustomerAccountHealth(CustomerAccountEntity customerAccount, ILocalizer l)
    {
        if (customerAccount.Tenant is { IsSuspended: true })
        {
            var locKey =
                customerAccount.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, l[locKey]);
        }

        if (customerAccount.Tenant is { IsActive: false } or { IsDeleted: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, l["auth.tenantDeactivated"]);

        if (!customerAccount.IsActive)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, l["auth.accountDeactivated"]);

        if (!customerAccount.IsAccountActivated)
            return Error.Unauthorized(
                ErrorCodes.AccountNotActivated,
                l["auth.accountNotActivated"]
            );

        if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(l, customerAccount.LockoutEnd)
            );
        }

        return null;
    }

    public static async Task<Result<TokenResponse>> MutateAndRotateSessionAsync(
        CustomerAccountEntity customerAccount,
        string newPassword,
        PasswordMutationKind kind,
        string? rawRefreshToken,
        string? deviceInfo,
        string? ipAddress,
        IPasswordMutationService passwordMutationService,
        ISessionIssuerService sessionIssuerService,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer l,
        CancellationToken ct
    )
    {
        var policyTenantId = customerAccount.TenantId != Guid.Empty ? customerAccount.TenantId : (Guid?)null;
        var validationContext = new PasswordValidationContext(
            TenantId: policyTenantId,
            Email: customerAccount.Email,
            Username: customerAccount.Username,
            FirstName: customerAccount.FirstName,
            LastName: customerAccount.LastName,
            TenantName: customerAccount.Tenant?.Name,
            TenantCode: customerAccount.Tenant?.Code
        );

        var candidateCheck = await passwordMutationService.ValidatePasswordCandidateAsync(
            PasswordPrincipalType.CustomerAccount,
            customerAccount.Id,
            customerAccount.PasswordHash,
            newPassword,
            policyTenantId,
            validationContext,
            checkCurrentAndHistory: true,
            ct
        );
        if (candidateCheck.IsFailure)
        {
            return candidateCheck.Error;
        }

        RefreshToken? existingToken = null;
        if (!string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            var candidate = await refreshTokenRepository.GetByTokenAsync(rawRefreshToken, ct);
            if (candidate is null || candidate.CustomerAccountId != customerAccount.Id || !candidate.IsActive)
            {
                return Error.Unauthorized(ErrorCodes.SessionRevoked, l["session.revoked"]);
            }

            existingToken = candidate;
        }

        var txResult = await unitOfWork.ExecuteInTransactionAsync(
            async txCt =>
            {
                var mutation = await passwordMutationService.MutateCustomerAccountPasswordAsync(
                    customerAccount,
                    newPassword,
                    new PasswordMutationOptions(
                        Kind: kind,
                        RevokeAllSessions: false,
                        MarkRevocationCache: false,
                        SendNotificationEmail: false,
                        CommitUnitOfWork: false,
                        RecordHistory: true,
                        ValidationContext: validationContext,
                        DetachNavigationsBeforeUpdate: false
                    ),
                    txCt
                );
                if (mutation.IsFailure)
                {
                    return Result.Failure(mutation.Error);
                }

                if (existingToken is not null)
                {
                    var revoked = await refreshTokenRepository.TryRevokeAsync(
                        existingToken.Id,
                        "Replaced by password change",
                        ct: txCt
                    );
                    if (!revoked)
                    {
                        return Result.Failure(
                            Error.Unauthorized(ErrorCodes.SessionRevoked, l["session.revoked"])
                        );
                    }
                }

                await refreshTokenRepository.RevokeAllForCustomerAccountAsync(
                    customerAccount.Id,
                    "Password changed — prior sessions revoked (OWASP V3.3.3)",
                    txCt
                );
                await unitOfWork.SaveChangesAsync(txCt);
                return Result.Success();
            },
            ct
        );
        if (txResult.IsFailure)
        {
            return txResult.Error;
        }

        var auditDetail = JsonSerializer.Serialize(
            new
            {
                CustomerAccountId = customerAccount.Id,
                Username = customerAccount.Username,
                Method = kind.ToString(),
            }
        );
        var displayName = $"{customerAccount.FirstName} {customerAccount.LastName}".Trim();
        var revokedAt = await passwordMutationService.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.CustomerAccount,
            customerAccount.Id,
            customerAccount.Email,
            string.IsNullOrWhiteSpace(displayName) ? customerAccount.Username : displayName,
            customerAccount.Username,
            kind,
            markRevocationCache: true,
            sendNotificationEmail: true,
            auditDetailJson: auditDetail,
            ct: ct
        );

        var session = await sessionIssuerService.IssueCustomerAccountSessionAsync(
            new CustomerAccountSessionIssueRequest(
                CustomerAccount: customerAccount,
                StaySignedIn: existingToken?.StaySignedIn ?? false,
                DeviceInfo: deviceInfo ?? existingToken?.DeviceInfo,
                IpAddress: ipAddress ?? existingToken?.IpAddress,
                EnforceMfaChallenge: false,
                IssuedAtUtc: (revokedAt ?? DateTimeOffset.UtcNow).AddMilliseconds(5),
                CheckPasswordExpiry: false,
                EnforceConcurrentSessionLimit: true,
                CommitUnitOfWork: true,
                ForceMustChangePasswordFalse: true,
                RecordLoginActivity: false,
                AbsoluteExpiresAtOverride: existingToken?.AbsoluteExpiresAt
            ),
            ct
        );

        return session.IsFailure ? session.Error : session.Value.Tokens;
    }
}
