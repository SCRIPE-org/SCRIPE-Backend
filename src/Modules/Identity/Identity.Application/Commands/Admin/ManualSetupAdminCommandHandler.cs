using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for ManualSetupAdminCommand.
/// Lets a super admin complete an email-invited admin's account setup on their behalf —
/// sets the password directly and chooses whether the admin must change it on next login,
/// instead of waiting for the admin to click the emailed setup link.
/// </summary>
public sealed class ManualSetupAdminCommandHandler
    : IRequestHandler<ManualSetupAdminCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="ManualSetupAdminCommandHandler"/> class.
    /// </summary>
    public ManualSetupAdminCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IPasswordMutationService passwordMutationService,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _passwordMutationService = passwordMutationService;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _l = localizer;
    }

    /// <summary>
    /// Handles the manual setup admin operation.
    /// </summary>
    public async Task<Result> Handle(ManualSetupAdminCommand request, CancellationToken ct)
    {
        if (request.NewPassword != request.ConfirmPassword)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, "Passwords do not match");
        }

        var idDecrypted = _idEncryption.TryDecrypt(request.AdminId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var id = idDecrypted.Value;

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Validate Data Scope BEFORE account-state checks to prevent cross-tenant existence oracles.
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.reset_password",
            ct
        );
        if (!AdminMutationScopeGuard.CanMutateAccount(admin, accessibleTenantIds))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (admin.IsAccountActivated)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Account is already activated. Use Reset Password to change an active admin's password."
            );
        }

        var recipientEmail = admin.Email;
        var displayName = admin.FirstName ?? admin.Username;
        var username = admin.Username;
        var tenantId =
            admin.TenantId
            ?? admin.AdminRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;

        var auditDetail = JsonSerializer.Serialize(
            new
            {
                AdminId = id,
                Username = username,
                request.MustChangePassword,
            }
        );

        var mutationResult = await _passwordMutationService.MutateAdminPasswordAsync(
            admin,
            request.NewPassword,
            new PasswordMutationOptions(
                Kind: PasswordMutationKind.ManualSetup,
                RevokeAllSessions: true,
                MarkRevocationCache: true,
                ClearMustChangePassword: !request.MustChangePassword,
                SetMustChangePassword: request.MustChangePassword,
                UnlockAccount: true,
                CommitUnitOfWork: false,
                SendNotificationEmail: false,
                RecordHistory: true,
                ValidationContext: new PasswordValidationContext(TenantId: tenantId),
                AuditDetailJson: auditDetail,
                RevocationReason:
                    "Account manually set up by administrator — all sessions revoked (OWASP V3.3.3)"
            ),
            ct
        );
        if (mutationResult.IsFailure)
        {
            return mutationResult.Error;
        }

        admin.IsAccountActivated = true;
        admin.AccountSetupTokenHash = null;
        admin.AccountSetupTokenExpiry = null;
        admin.AccountSetupTokenFailedAttempts = 0;

        await _unitOfWork.SaveChangesAsync(ct);

        await _passwordMutationService.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.Admin,
            admin.Id,
            recipientEmail,
            displayName,
            username,
            PasswordMutationKind.ManualSetup,
            markRevocationCache: true,
            sendNotificationEmail: false,
            auditDetailJson: auditDetail,
            ct
        );

        return Result.Success();
    }
}
