using Core.Domain.Entities;

namespace Identity.Application.Commands.User;

public sealed partial class UserLoginCommandHandler
{
    private async Task ApplyPasswordExpiryIfNeededAsync(
        Domain.Entities.User user,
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
                $"Password expired for user '{user.Username}' — forcing change",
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
