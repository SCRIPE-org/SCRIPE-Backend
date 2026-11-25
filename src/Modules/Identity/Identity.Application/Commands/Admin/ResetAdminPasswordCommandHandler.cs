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
/// Handler for ResetAdminPasswordCommand
/// </summary>
public sealed class ResetAdminPasswordCommandHandler
    : IRequestHandler<ResetAdminPasswordCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResetAdminPasswordCommandHandler"/> class.
    /// </summary>
    public ResetAdminPasswordCommandHandler(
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
    /// Handles the reset admin password operation.
    /// </summary>
    public async Task<Result> Handle(ResetAdminPasswordCommand request, CancellationToken ct)
    {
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

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.reset_password",
            ct
        );
        if (!AdminMutationScopeGuard.CanMutateAccount(admin, accessibleTenantIds))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        var recipientEmail = admin.Email;
        var displayName = admin.FirstName ?? admin.Username;
        var username = admin.Username;
        var tenantId =
            admin.TenantId
            ?? admin.AdminRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;
        var resolvedTenant =
            admin.Tenant
            ?? admin.AdminRoles.FirstOrDefault(ar => ar.Tenant is not null)?.Tenant;

        var auditDetail = JsonSerializer.Serialize(new { AdminId = id, Username = username });
        var mutationResult = await _passwordMutationService.MutateAdminPasswordAsync(
            admin,
            request.NewPassword,
            new PasswordMutationOptions(
                Kind: PasswordMutationKind.AdminReset,
                RevokeAllSessions: true,
                MarkRevocationCache: true,
                ClearMustChangePassword: false,
                SetMustChangePassword: true,
                UnlockAccount: true,
                CommitUnitOfWork: false,
                SendNotificationEmail: true,
                RecordHistory: true,
                ValidationContext: new PasswordValidationContext(
                    TenantId: tenantId,
                    Email: admin.Email,
                    Username: admin.Username,
                    FirstName: admin.FirstName,
                    LastName: admin.LastName,
                    TenantName: resolvedTenant?.Name,
                    TenantCode: resolvedTenant?.Code
                ),
                AuditDetailJson: auditDetail,
                RevocationReason:
                    "Password reset by administrator — all sessions revoked (OWASP V3.3.3)"
            ),
            ct
        );
        if (mutationResult.IsFailure)
        {
            return mutationResult.Error;
        }

        // Activate account if it was pending setup (email invitation flow); never force-reactivate disabled accounts.
        if (!admin.IsAccountActivated)
        {
            admin.IsAccountActivated = true;
            admin.AccountSetupTokenHash = null;
            admin.AccountSetupTokenExpiry = null;
            admin.AccountSetupTokenFailedAttempts = 0;
        }

        await _unitOfWork.SaveChangesAsync(ct);

        await _passwordMutationService.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.Admin,
            admin.Id,
            recipientEmail,
            displayName,
            username,
            PasswordMutationKind.AdminReset,
            markRevocationCache: true,
            sendNotificationEmail: true,
            auditDetailJson: auditDetail,
            ct
        );

        return Result.Success();
    }
}
