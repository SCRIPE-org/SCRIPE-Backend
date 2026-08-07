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

        await _unitOfWork.SaveChangesAsync(ct);

        // Revoking the refresh token alone doesn't touch any access token this admin already
        // holds — it would otherwise stay valid for its full remaining lifetime. Mark the account
        // so the next request with that token is rejected outright.
        _revocationCache.MarkRevoked(admin.Id);

        // Audit password reset event
        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasswordReset,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = id, Username = admin.Username }
            ),
            ct
        );

        return Result.Success();
    }
}
