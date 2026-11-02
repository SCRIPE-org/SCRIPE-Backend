using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for ResetAdminPasswordCommand
/// </summary>
public sealed class ResetAdminPasswordCommandHandler : IRequestHandler<ResetAdminPasswordCommand, Result>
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
    private readonly IEmailSender _emailSender;
    private readonly ILogger<ResetAdminPasswordCommandHandler> _logger;
    private readonly ILocalizer _l;

    public ResetAdminPasswordCommandHandler(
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
        IEmailSender emailSender,
        ILogger<ResetAdminPasswordCommandHandler> logger,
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
        _emailSender = emailSender;
        _logger = logger;
        _l = localizer;
    }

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

        // Activate account if it was pending setup (email invitation flow)
        if (!admin.IsAccountActivated)
        {
            admin.IsAccountActivated = true;
            admin.AccountSetupTokenHash = null;
            admin.AccountSetupTokenExpiry = null;
        }

        // Clear account lockout state if any
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;

        // Force password change on next login
        admin.MustChangePassword = true;

        // OWASP ASVS V3.3.3: an admin-forced password reset is a remediation action — the target
        // account may be compromised. Invalidate ALL of its active sessions, mirroring
        // ChangeAdminPasswordCommandHandler / AdminResetPasswordWithOtpCommandHandler.
        await _refreshTokenRepository.RevokeAllForAdminAsync(
            admin.Id,
            "Password reset by administrator — all sessions revoked (OWASP V3.3.3)",
            ct
        );

        // GetWithRolesAsync's projection is .AsNoTracking() (single-query perf optimization) —
        // the mutations above are on a detached instance EF isn't watching. Without this,
        // SaveChangesAsync has nothing to persist and silently no-ops (confirmed live: a 204
        // came back and the row never changed).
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

        // Revoking the refresh token alone doesn't touch any access token this admin already
        // holds — it would otherwise stay valid for its full remaining lifetime. Mark the account
        // so the next request with that token is rejected outright.
        await _revocationCache.MarkRevokedAsync(admin.Id, ct);

        // Audit password reset event
        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasswordReset,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = id, Username = admin.Username }
            ),
            ct
        );

        // Notify the TARGET admin — this action lets another administrator set their password
        // without them doing anything, so they must be told it happened. A failed notification
        // must never fail the reset itself — same non-blocking try/catch used across this
        // codebase's other password-change paths.
        try
        {
            await _emailSender.ForRole(EmailSenderRole.Auth).SendTemplatedEmailAsync(
                admin.Email,
                "PasswordChanged",
                new Dictionary<string, string>
                {
                    { "UserName", admin.FirstName ?? admin.Username }
                },
                ct
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send admin password-reset notification email");
        }

        return Result.Success();
    }
}
