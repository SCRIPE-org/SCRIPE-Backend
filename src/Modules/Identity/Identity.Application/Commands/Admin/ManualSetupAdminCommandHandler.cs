using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for ManualSetupAdminCommand.
/// Lets a super admin complete an email-invited admin's account setup on their behalf —
/// sets the password directly and chooses whether the admin must change it on next login,
/// instead of waiting for the admin to click the emailed setup link.
/// </summary>
public sealed class ManualSetupAdminCommandHandler : IRequestHandler<ManualSetupAdminCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAuditService _auditService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;
    private readonly ILocalizer _l;

    public ManualSetupAdminCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IPasswordHasher passwordHasher,
        ITenantPasswordValidator passwordValidator,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAuditService auditService,
        IRefreshTokenRepository refreshTokenRepository,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _passwordHasher = passwordHasher;
        _passwordValidator = passwordValidator;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _auditService = auditService;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _l = localizer;
    }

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

        // Manual Setup is for admins still pending the email-invitation flow — the same
        // guard ResendAccountSetupEmailCommandHandler uses. An already-activated admin
        // has a real password of their own choosing; changing it is ResetAdminPasswordCommand's
        // job, not this one's. Without this guard the two commands overlap silently and
        // Manual Setup would double as an undocumented second reset-password path.
        if (admin.IsAccountActivated)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Account is already activated. Use Reset Password to change an active admin's password."
            );
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.update",
            ct
        );
        if (accessibleTenantIds != null)
        {
            var adminTenantIds = admin
                .AdminRoles.Where(ar => ar.TenantId.HasValue)
                .Select(ar => ar.TenantId.GetValueOrDefault())
                .ToList();

            if (adminTenantIds.Count == 0 && accessibleTenantIds.Any())
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            if (
                adminTenantIds.Count > 0
                && !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            if (admin.AdminRoles.All(ar => !ar.TenantId.HasValue) && accessibleTenantIds.Any())
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }

        // Validate password against tenant policy
        var tenantId = admin.AdminRoles
            .FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;
        var passwordResult = await _passwordValidator.ValidateAsync(
            request.NewPassword,
            tenantId,
            ct
        );
        if (passwordResult.IsFailure)
        {
            return passwordResult;
        }

        // Update password hash and tracking fields
        admin.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        admin.PasswordLastChanged = DateTime.UtcNow;

        // Complete setup — clears the pending email-invitation state
        admin.IsAccountActivated = true;
        admin.AccountSetupTokenHash = null;
        admin.AccountSetupTokenExpiry = null;

        // Clear account lockout state if any
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;

        // Caller-controlled — unlike a forced password reset, manual setup lets the admin
        // decide whether the target must change this password on next login.
        admin.MustChangePassword = request.MustChangePassword;

        // OWASP ASVS V3.3.3 parity with ResetAdminPasswordCommandHandler: a credential was
        // just set by someone other than the account holder, so any existing sessions
        // (e.g. from a leaked prior setup link) should not remain valid.
        await _refreshTokenRepository.RevokeAllForAdminAsync(
            admin.Id,
            "Account manually set up by administrator — all sessions revoked (OWASP V3.3.3)",
            ct
        );

        // GetWithRolesAsync's projection is .AsNoTracking() (single-query perf optimization) —
        // the mutations above are on a detached instance EF isn't watching. Without this,
        // SaveChangesAsync has nothing to persist and silently no-ops.
        //
        // Tenant/AdminRoles were only needed for the scope/policy checks above — DbSet.Update()
        // walks the full entity graph and tries to re-attach them, but they're already tracked
        // elsewhere in this DbContext scope (confirmed live: caused ENTITY_OPERATION_CONFLICT
        // on Tenant). Clear them first so only the Admin row itself gets attached.
        admin.Tenant = null;
        admin.AdminRoles = [];
        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);
        _auditHubSubscriptions.RequestAdminRevocation(admin.Id);

        await _revocationCache.MarkRevokedAsync(admin.Id, ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.ManualAccountSetup,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = id, Username = admin.Username, request.MustChangePassword }
            ),
            ct
        );

        return Result.Success();
    }
}
