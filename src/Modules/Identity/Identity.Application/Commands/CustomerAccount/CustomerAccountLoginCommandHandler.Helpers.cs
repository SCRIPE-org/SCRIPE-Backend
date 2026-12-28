using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.Services;

namespace Identity.Application.Commands.CustomerAccount;

public sealed partial class CustomerAccountLoginCommandHandler
{
    private async Task<Error?> ValidateOriginOrRejectAsync(
        CustomerAccountLoginCommand request,
        Domain.Entities.CustomerAccount customerAccount,
        CancellationToken ct
    )
    {
        if (_authOriginPolicyEvaluator is null)
            return null;

        var originError = await _authOriginPolicyEvaluator.ValidateCustomerAccountLoginOriginAsync(
            request.RequestOrigin,
            customerAccount.TenantId,
            customerAccount.Tenant?.Code,
            ct
        );
        if (originError is null)
            return null;

        ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
        await LogAttemptAsync(request.Username, false, "Origin policy rejected", ct);
        return originError;
    }

    private async Task ApplyPasswordExpiryIfNeededAsync(
        Domain.Entities.CustomerAccount customerAccount,
        CancellationToken ct
    )
    {
        if (
            customerAccount.MustChangePassword
            || _tenantPasswordValidator is null
            || customerAccount.TenantId == Guid.Empty
        )
        {
            return;
        }

        var expired = await _tenantPasswordValidator.IsPasswordExpiredAsync(
            customerAccount.PasswordLastChanged,
            customerAccount.TenantId,
            ct
        );
        if (!expired)
        {
            return;
        }

        customerAccount.MustChangePassword = true;
        if (_auditService is not null)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.PasswordExpired,
                $"Password expired for customer account '{customerAccount.Username}' — forcing change",
                ct
            );
        }
    }

    private async Task RecordInvalidPasswordAsync(
        Domain.Entities.CustomerAccount customerAccount,
        string identifier,
        CancellationToken ct
    )
    {
        var maxAttempts = Math.Max(1, _securityOptions.MaxFailedAttempts);
        var lockoutMinutes = Math.Max(1, _securityOptions.LockoutMinutes);
        if (_securityPolicyService is not null)
        {
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(
                customerAccount.TenantId != Guid.Empty ? customerAccount.TenantId : null,
                ct
            );
            if (policy.Lockout.MaxAttempts > 0)
                maxAttempts = policy.Lockout.MaxAttempts;
            if (policy.Lockout.LockoutMinutes > 0)
                lockoutMinutes = policy.Lockout.LockoutMinutes;
        }

        customerAccount.RecordFailedAttempt(maxAttempts, lockoutMinutes);
        await _unitOfWork.SaveChangesAsync(ct);

        var locked =
            customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow;
        await LogAttemptAsync(
            identifier,
            false,
            locked ? "Account locked" : "Invalid password",
            ct
        );
    }

    private Task LogAttemptAsync(
        string identifier,
        bool succeeded,
        string? reason,
        CancellationToken ct
    ) =>
        _auditService is null
            ? Task.CompletedTask
            : _auditService.LogLoginAttemptAsync(
                identifier,
                succeeded,
                isOperationalUser: false,
                reason,
                ct
            );
}
