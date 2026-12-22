using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Services;

/// <summary>
/// End-user password mutation, initial history recording, and validation guards
/// for <see cref="PasswordMutationService"/>.
/// </summary>
public sealed partial class PasswordMutationService
{
    /// <inheritdoc />
    public async Task<Result<PasswordMutationOutcome>> MutateCustomerAccountPasswordAsync(
        CustomerAccount user,
        string newPassword,
        PasswordMutationOptions options,
        CancellationToken ct = default
    )
    {
        var guardError = CheckImpersonationAndCurrentPassword(user.PasswordHash, options);
        if (guardError is not null)
        {
            return guardError;
        }

        var effectiveTenantId = options.ValidationContext?.TenantId ?? user.TenantId;
        var validationContext = BuildCustomerAccountValidationContext(
            user,
            options.ValidationContext
        );
        var candidateResult = await ValidatePasswordCandidateAsync(
            PasswordPrincipalType.CustomerAccount,
            user.Id,
            user.PasswordHash,
            newPassword,
            effectiveTenantId,
            validationContext,
            checkCurrentAndHistory: true,
            ct
        );
        if (candidateResult.IsFailure)
        {
            return candidateResult.Error;
        }

        var now = DateTime.UtcNow;
        var previousHash = user.PasswordHash;
        var newHash = _passwordHasher.Hash(newPassword);
        var recipientEmail = user.Email;
        var displayName = user.FirstName ?? user.Username;
        var username = user.Username;

        user.PasswordHash = newHash;
        user.PasswordLastChanged = now;
        if (options.SetMustChangePassword)
        {
            user.MustChangePassword = true;
        }
        else if (options.ClearMustChangePassword)
        {
            user.MustChangePassword = false;
        }

        if (options.UnlockAccount)
        {
            user.FailedLoginAttempts = 0;
            user.LockoutEnd = null;
        }

        _customerAccountRepository.MarkPasswordCredentialsUpdated(user);

        if (options.RecordHistory)
        {
            await AppendPasswordHistoryAsync(
                PasswordPrincipalType.CustomerAccount,
                user.Id,
                previousHash,
                newHash,
                effectiveTenantId,
                now,
                ct
            );
        }

        using var rlsScope = BeginPreAuthScopeIfUnauthenticated(
            "PasswordMutationService.MutateCustomerAccountPasswordAsync"
        );
        if (options.RevokeAllSessions)
        {
            await _refreshTokenRepository.RevokeAllForCustomerAccountAsync(
                user.Id,
                ResolveRevocationReason(options),
                ct
            );
        }

        DateTimeOffset? revocationCutoff = null;
        if (options.CommitUnitOfWork)
        {
            await _unitOfWork.SaveChangesAsync(ct);
            revocationCutoff = await PublishPasswordChangedSideEffectsAsync(
                PasswordPrincipalType.CustomerAccount,
                user.Id,
                recipientEmail,
                displayName,
                username,
                options.Kind,
                options.MarkRevocationCache,
                options.SendNotificationEmail,
                options.AuditDetailJson,
                ct
            );
        }

        return new PasswordMutationOutcome(
            user.Id,
            PasswordPrincipalType.CustomerAccount,
            now,
            revocationCutoff
        );
    }

    /// <inheritdoc />
    public async Task RecordInitialPasswordHistoryAsync(
        PasswordPrincipalType principalType,
        Guid principalId,
        string passwordHash,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrEmpty(passwordHash))
        {
            return;
        }

        var policy = await _securityPolicyService.GetPasswordPolicyAsync(tenantId, ct);
        if (policy.HistoryCount <= 0)
        {
            return;
        }

        await _passwordHistoryRepository.AddAsync(
            new PasswordHistory
            {
                Id = Guid.NewGuid(),
                PrincipalType = principalType,
                PrincipalId = principalId,
                PasswordHash = passwordHash,
                RecordedAtUtc = DateTime.UtcNow,
            },
            ct
        );
    }

    private Error? CheckImpersonationAndCurrentPassword(
        string? currentHash,
        PasswordMutationOptions options
    )
    {
        if (!options.AllowDuringImpersonation && _currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["password.impersonationForbidden"]
            );
        }

        if (options.RequireCurrentPassword)
        {
            if (
                string.IsNullOrEmpty(options.CurrentPassword)
                || string.IsNullOrEmpty(currentHash)
                || !_passwordHasher.Verify(options.CurrentPassword, currentHash)
            )
            {
                return Error.Validation(ErrorCodes.PasswordIncorrect, _l["password.incorrect"]);
            }
        }

        return null;
    }

    private static PasswordValidationContext BuildAdminValidationContext(
        global::Identity.Domain.Entities.User admin,
        PasswordValidationContext? overrideContext
    ) =>
        new(
            TenantId: overrideContext?.TenantId ?? admin.TenantId,
            Email: overrideContext?.Email ?? admin.Email,
            Username: overrideContext?.Username ?? admin.Username,
            FirstName: overrideContext?.FirstName ?? admin.FirstName,
            LastName: overrideContext?.LastName ?? admin.LastName,
            TenantName: overrideContext?.TenantName ?? admin.Tenant?.Name,
            TenantCode: overrideContext?.TenantCode ?? admin.Tenant?.Code
        );

    private IDisposable? BeginPreAuthScopeIfUnauthenticated(string operation) =>
        _currentUser.IsAuthenticated
            ? null
            : Core.Infrastructure.RowLevelSecurity.RlsElevationScope.BeginAmbient(
                Core.Domain.RowLevelSecurity.RlsElevationReason.PreAuthLookup,
                operation
            );

    private static PasswordValidationContext BuildCustomerAccountValidationContext(
        CustomerAccount user,
        PasswordValidationContext? overrideContext
    ) =>
        new(
            TenantId: overrideContext?.TenantId ?? user.TenantId,
            Email: overrideContext?.Email ?? user.Email,
            Username: overrideContext?.Username ?? user.Username,
            FirstName: overrideContext?.FirstName ?? user.FirstName,
            LastName: overrideContext?.LastName ?? user.LastName,
            TenantName: overrideContext?.TenantName ?? user.Tenant?.Name,
            TenantCode: overrideContext?.TenantCode ?? user.Tenant?.Code
        );
}
