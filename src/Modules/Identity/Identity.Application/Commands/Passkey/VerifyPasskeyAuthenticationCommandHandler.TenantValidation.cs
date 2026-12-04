using Core.Application.Common;
using Core.Application.Localization;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Tenant health validation helper for <see cref="VerifyPasskeyAuthenticationHandler"/>.
/// </summary>
public sealed partial class VerifyPasskeyAuthenticationHandler
{
    private async Task<Error?> ValidateTenantRecordAsync(
        Identity.Domain.Entities.Admin loaded,
        string fallbackUsername,
        CancellationToken ct
    )
    {
        var auditUsername = loaded.Username ?? fallbackUsername;
        if (loaded.Tenant is { IsActive: false } or { IsDeleted: true })
        {
            await _auditService.LogLoginAttemptAsync(
                auditUsername,
                false,
                true,
                "Tenant inactive or deleted (passkey)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        }

        if (loaded.Tenant is { IsSuspended: true })
        {
            var locKey =
                loaded.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            await _auditService.LogLoginAttemptAsync(
                auditUsername,
                false,
                true,
                "Tenant suspended (passkey)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        return null;
    }
}
