using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Application.Commands.Auth;

public sealed partial class AdminResetPasswordWithOtpCommandHandler
{
    private async Task<Result<PasswordMutationKind>> ConsumeCredentialTransactionalAsync(
        CredentialCheckResult credential,
        string normalizedEmail,
        string code,
        DateTime now,
        PasswordMutationKind mutationKind,
        CancellationToken txCt
    )
    {
        if (credential.TokenEntity is not null)
        {
            if (
                !await _passwordResetTokenRepository.TryConsumeAsync(
                    credential.TokenEntity.Id,
                    now,
                    txCt
                )
            )
            {
                return Error.Validation(
                    ErrorCodes.OtpInvalidOrExpired,
                    _l["otp.invalidOrExpired"]
                );
            }

            if (
                credential.TokenEntity.Purpose == PasswordResetToken.PurposeResetGrant
                && credential.TokenEntity.SourceCredentialId is Guid sourceId
            )
            {
                var consumedMagicSource =
                    await _passwordResetTokenRepository.TryConsumeAsync(
                        sourceId,
                        now,
                        txCt
                    );
                if (consumedMagicSource)
                {
                    return Result.Success(PasswordMutationKind.PasswordResetMagicLink);
                }

                var consumedOtpSource = await _otpService.ConsumeByIdAsync(
                    sourceId,
                    normalizedEmail,
                    OtpPurpose.PasswordReset,
                    expectedCode: null,
                    txCt
                );
                if (!consumedOtpSource)
                {
                    return Error.Validation(
                        ErrorCodes.OtpInvalidOrExpired,
                        _l["otp.invalidOrExpired"]
                    );
                }

                return Result.Success(PasswordMutationKind.PasswordResetOtp);
            }

            return Result.Success(mutationKind);
        }

        if (
            !credential.OtpId.HasValue
            || !await _otpService.ConsumeByIdAsync(
                credential.OtpId.Value,
                normalizedEmail,
                OtpPurpose.PasswordReset,
                code,
                txCt
            )
        )
        {
            return Error.Validation(
                ErrorCodes.OtpInvalidOrExpired,
                _l["otp.invalidOrExpired"]
            );
        }

        return Result.Success(mutationKind);
    }
}
