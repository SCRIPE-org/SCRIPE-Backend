using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Credential verification, workspace selection, and mutation helpers for
/// <see cref="AdminResetPasswordWithOtpCommandHandler"/>.
/// </summary>
public sealed partial class AdminResetPasswordWithOtpCommandHandler
{
    private readonly record struct CredentialCheckResult(
        bool IsValid,
        bool UsingOtpCredential,
        PasswordResetToken? TokenEntity,
        Guid? OtpId,
        HashSet<Guid>? AllowedTenantIds
    );

    private async Task<CredentialCheckResult> ValidateCredentialAsync(
        AdminResetPasswordWithOtpCommand request,
        string normalizedEmail,
        DateTime now,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(request.ResetGrantToken))
        {
            var grantHash = PasswordRecoveryHelpers.ComputeLowerSha256Hex(request.ResetGrantToken);
            var grantToken = await _passwordResetTokenRepository.FindByEmailAndTokenHashAsync(
                normalizedEmail,
                grantHash,
                PasswordResetToken.PurposeResetGrant,
                ct
            );
            if (!await EnsureTokenValidOrIncrementAsync(grantToken, now, ct))
            {
                return default;
            }

            return new CredentialCheckResult(
                true,
                false,
                grantToken,
                null,
                PasswordRecoveryHelpers.DeserializeAllowedTenantIds(
                    grantToken!.AllowedTenantIdsJson
                )
            );
        }

        if (
            PasswordRecoveryHelpers.ResolveMethod(request.Method, request.Code)
            == PasswordResetToken.PurposeMagicLink
        )
        {
            var magicHash = PasswordRecoveryHelpers.ComputeLowerSha256Hex(request.Code);
            var magicToken = await _passwordResetTokenRepository.FindByEmailAndTokenHashAsync(
                normalizedEmail,
                magicHash,
                PasswordResetToken.PurposeMagicLink,
                ct
            );
            if (!await EnsureTokenValidOrIncrementAsync(magicToken, now, ct))
            {
                return default;
            }

            return new CredentialCheckResult(
                true,
                false,
                magicToken,
                null,
                PasswordRecoveryHelpers.DeserializeAllowedTenantIds(
                    magicToken!.AllowedTenantIdsJson
                )
            );
        }

        var otpPeek = await _otpService.PeekOtpAsync(
            normalizedEmail,
            request.Code,
            OtpPurpose.PasswordReset,
            ct
        );
        if (!otpPeek.IsValid || !otpPeek.OtpId.HasValue)
        {
            return default;
        }

        HashSet<Guid>? otpAllowedTenants = null;
        var scopeHash = PasswordRecoveryHelpers.ComputeLowerSha256Hex(
            otpPeek.OtpId.Value.ToString("N")
        );
        var scopeToken = await _passwordResetTokenRepository.FindByEmailAndTokenHashAsync(
            normalizedEmail,
            scopeHash,
            PasswordRecoveryHelpers.PurposeOtpScope,
            ct
        );
        if (scopeToken is not null)
        {
            if (!scopeToken.IsCurrentlyValid(now))
            {
                return default;
            }

            otpAllowedTenants = PasswordRecoveryHelpers.DeserializeAllowedTenantIds(
                scopeToken.AllowedTenantIdsJson
            );
        }

        return new CredentialCheckResult(true, true, null, otpPeek.OtpId, otpAllowedTenants);
    }

    private async Task<bool> EnsureTokenValidOrIncrementAsync(
        PasswordResetToken? token,
        DateTime now,
        CancellationToken ct
    )
    {
        if (token is null)
        {
            return false;
        }

        if (token.IsCurrentlyValid(now))
        {
            return true;
        }

        if (!token.IsConsumed)
        {
            await _passwordResetTokenRepository.TryIncrementFailedAttemptsAsync(
                token.Id,
                PasswordResetToken.MaxVerificationAttempts,
                ct
            );
        }

        return false;
    }

    private Result<IReadOnlyList<Domain.Entities.Admin>> SelectWorkspaces(
        IReadOnlyList<Domain.Entities.Admin> permittedAdmins,
        string[]? requestedTenantIds
    )
    {
        if (requestedTenantIds is null || requestedTenantIds.Length == 0)
        {
            return Result.Success<IReadOnlyList<Domain.Entities.Admin>>(permittedAdmins);
        }

        var decrypted = new List<Guid>(requestedTenantIds.Length);
        foreach (var rawTenantId in requestedTenantIds)
        {
            if (string.IsNullOrWhiteSpace(rawTenantId))
            {
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant identifier.");
            }

            var dec = _idEncryption.TryDecrypt(rawTenantId);
            if (!dec.HasValue)
            {
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant identifier.");
            }

            decrypted.Add(dec.Value);
        }

        var allowedKeys = permittedAdmins.Select(a => a.TenantId ?? Guid.Empty).ToHashSet();
        if (decrypted.Any(id => !allowedKeys.Contains(id)))
        {
            return Error.Validation(ErrorCodes.Forbidden, "Requested workspace is not authorized.");
        }

        var selectedKeys = decrypted.ToHashSet();
        var selected = permittedAdmins
            .Where(a => selectedKeys.Contains(a.TenantId ?? Guid.Empty))
            .ToList();

        return selected.Count > 0
            ? Result.Success<IReadOnlyList<Domain.Entities.Admin>>(selected)
            : Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
    }

    private async Task<Result> MutateSelectedAdminsAsync(
        IReadOnlyList<Domain.Entities.Admin> adminsToReset,
        string newPassword,
        PasswordMutationKind mutationKind,
        CancellationToken ct
    )
    {
        foreach (var admin in adminsToReset)
        {
            var result = await _passwordMutationService.MutateAdminPasswordAsync(
                admin,
                newPassword,
                new PasswordMutationOptions(
                    Kind: mutationKind,
                    RevokeAllSessions: true,
                    MarkRevocationCache: false,
                    ClearMustChangePassword: true,
                    UnlockAccount: true,
                    CommitUnitOfWork: false,
                    SendNotificationEmail: false,
                    RecordHistory: true,
                    ValidationContext: BuildValidationContext(admin)
                ),
                ct
            );
            if (result.IsFailure)
            {
                return result.Error;
            }

            admin.PasswordResetTokenHash = null;
            admin.PasswordResetTokenExpiry = null;
        }

        return Result.Success();
    }

    private static PasswordValidationContext BuildValidationContext(Domain.Entities.Admin admin) =>
        new(
            TenantId: admin.TenantId,
            Email: admin.Email,
            Username: admin.Username,
            FirstName: admin.FirstName,
            LastName: admin.LastName,
            TenantName: admin.Tenant?.Name,
            TenantCode: admin.Tenant?.Code
        );
}
