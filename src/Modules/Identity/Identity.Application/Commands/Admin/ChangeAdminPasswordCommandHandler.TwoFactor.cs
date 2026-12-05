using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.Auth;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Second-factor (TOTP, backup code, and Passkey Sudo) verification helper for <see cref="ChangeAdminPasswordCommandHandler"/>.
/// </summary>
public sealed partial class ChangeAdminPasswordCommandHandler
{
    private async Task<Error?> VerifySecondFactorAsync(
        AdminEntity admin,
        Guid? policyTenantId,
        string? rawCode,
        bool allowPasskeySudoFallback,
        CancellationToken ct
    )
    {
        var code = rawCode?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            if (allowPasskeySudoFallback && _sudoService is not null)
            {
                var sudo = await _sudoService.ValidateCurrentSessionElevationAsync(
                    admin.Id,
                    null,
                    ct
                );
                if (
                    sudo.IsValid
                    && string.Equals(sudo.MethodUsed, "passkey", StringComparison.OrdinalIgnoreCase)
                )
                    return null;
                if (!sudo.IsValid)
                    return Error.Forbidden(
                        sudo.FailureCode ?? "Identity.SudoRequired",
                        sudo.FailureMessage ?? "Passkey Sudo elevation or TOTP code is required."
                    );
            }
            return Error.Validation(ErrorCodes.TwoFactorCodeRequired, _l["twoFactor.codeRequired"]);
        }

        var totpStatus = await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
            admin,
            code,
            _tfaService,
            _distributedCache,
            ct
        );
        if (totpStatus == TotpVerificationStatus.Valid)
            return null;
        if (totpStatus == TotpVerificationStatus.Replayed)
            return Error.Validation(
                ErrorCodes.TwoFactorCodeAlreadyUsed,
                _l["twoFactor.codeAlreadyUsed"]
            );
        if (admin.VerifyAndConsumeBackupCode(code, _tfaService.HashBackupCode))
            return null;

        await AccountLockoutRecordingHelper.RecordAdminFailureAsync(
            admin,
            policyTenantId,
            "Invalid 2FA code on admin password change",
            _securityPolicyService,
            _unitOfWork,
            _auditService,
            ct: ct
        );
        return Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
    }
}
