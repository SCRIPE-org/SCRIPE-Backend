using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Customer account password mutation, initial history recording, and validation guards
/// for <see cref="PasswordMutationService"/>.
/// </summary>
public sealed partial class PasswordMutationService
{
    /// <inheritdoc />
    public async Task<Result<PasswordMutationOutcome>> MutateCustomerAccountPasswordAsync(
        CustomerAccount customerAccount,
        string newPassword,
        PasswordMutationOptions options,
        CancellationToken ct = default
    )
    {
        var guardError = CheckImpersonationAndCurrentPassword(
            customerAccount.PasswordHash,
            options
        );
        if (guardError is not null)
        {
            return guardError;
        }

        var effectiveTenantId = options.ValidationContext?.TenantId ?? customerAccount.TenantId;
        var validationContext = BuildCustomerAccountValidationContext(
            customerAccount,
            options.ValidationContext
        );
        var candidateResult = await ValidatePasswordCandidateAsync(
            PasswordPrincipalType.CustomerAccount,
            customerAccount.Id,
            customerAccount.PasswordHash,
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
        var previousHash = customerAccount.PasswordHash;
        var newHash = _passwordHasher.Hash(newPassword);
        var recipientEmail = customerAccount.Email;
        var displayName = customerAccount.FirstName ?? customerAccount.Username;
        var username = customerAccount.Username;

        customerAccount.PasswordHash = newHash;
        customerAccount.PasswordLastChanged = now;
        if (options.SetMustChangePassword)
        {
            customerAccount.MustChangePassword = true;
        }
        else if (options.ClearMustChangePassword)
        {
            customerAccount.MustChangePassword = false;
        }

        if (options.UnlockAccount)
        {
            customerAccount.FailedLoginAttempts = 0;
            customerAccount.LockoutEnd = null;
        }

        _customerAccountRepository.MarkPasswordCredentialsUpdated(customerAccount);

        if (options.RecordHistory)
        {
            await AppendPasswordHistoryAsync(
                PasswordPrincipalType.CustomerAccount,
                customerAccount.Id,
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
                customerAccount.Id,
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
                customerAccount.Id,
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
            customerAccount.Id,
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

    private static PasswordValidationContext BuildUserValidationContext(
        global::Identity.Domain.Entities.User user,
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

    private IDisposable? BeginPreAuthScopeIfUnauthenticated(string operation) =>
        _currentUser.IsAuthenticated
            ? null
            : Core.Infrastructure.RowLevelSecurity.RlsElevationScope.BeginAmbient(
                Core.Domain.RowLevelSecurity.RlsElevationReason.PreAuthLookup,
                operation
            );

    private static PasswordValidationContext BuildCustomerAccountValidationContext(
        CustomerAccount customerAccount,
        PasswordValidationContext? overrideContext
    ) =>
        new(
            TenantId: overrideContext?.TenantId ?? customerAccount.TenantId,
            Email: overrideContext?.Email ?? customerAccount.Email,
            Username: overrideContext?.Username ?? customerAccount.Username,
            FirstName: overrideContext?.FirstName ?? customerAccount.FirstName,
            LastName: overrideContext?.LastName ?? customerAccount.LastName,
            TenantName: overrideContext?.TenantName ?? customerAccount.Tenant?.Name,
            TenantCode: overrideContext?.TenantCode ?? customerAccount.Tenant?.Code
        );
}
