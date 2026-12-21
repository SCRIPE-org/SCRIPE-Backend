using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.Services;

namespace Identity.Application.Commands.CustomerAccount;

public sealed partial class CustomerAccountLoginCommandHandler
{
    private async Task<Error?> ValidateOriginOrRejectAsync(
        CustomerAccountLoginCommand request,
        Domain.Entities.CustomerAccount user,
        CancellationToken ct
    )
    {
        if (_authOriginPolicyEvaluator is null)
            return null;

        var originError = await _authOriginPolicyEvaluator.ValidateCustomerAccountLoginOriginAsync(
            request.RequestOrigin,
            user.TenantId,
            user.Tenant?.Code,
            ct
        );
        if (originError is null)
            return null;

        ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
        await LogAttemptAsync(request.Username, false, "Origin policy rejected", ct);
        return originError;
    }

    private async Task ApplyPasswordExpiryIfNeededAsync(
        Domain.Entities.CustomerAccount user,
        CancellationToken ct
    )
    {
        if (
            user.MustChangePassword
            || _tenantPasswordValidator is null
            || user.TenantId == Guid.Empty
        )
        {
            return;
        }

        var expired = await _tenantPasswordValidator.IsPasswordExpiredAsync(
            user.PasswordLastChanged,
            user.TenantId,
            ct
        );
        if (!expired)
        {
            return;
        }

        user.MustChangePassword = true;
        if (_auditService is not null)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.PasswordExpired,
                $"Password expired for customer account '{user.Username}' — forcing change",
                ct
            );
        }
    }

    private Task LogAttemptAsync(
        string identifier,
        bool succeeded,
        string? reason,
        CancellationToken ct
    ) =>
        _auditService is null
            ? Task.CompletedTask
            : _auditService.LogLoginAttemptAsync(identifier, succeeded, isAdmin: false, reason, ct);
}
