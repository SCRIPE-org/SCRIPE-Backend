using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;
using AstraFlow.Mapper;
using Core.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for verifying 2FA code during login.
/// Completes the login flow for accounts with 2FA enabled.
/// Generates lean JWT and primes permission cache.
/// </summary>
public sealed class Verify2FACommandHandler : ICommandHandler<Verify2FACommand, Verify2FAResult>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IAuditService _auditService;
    private readonly SecurityOptions _securityOptions;
    private readonly ILocalizer _l;
    private readonly IMapper _mapper;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;

    public Verify2FACommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        IJwtService jwtService,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IAuditService auditService,
        IOptions<SecurityOptions> securityOptions,
        ILocalizer localizer,
        IMapper mapper,
        IIdEncryptionService idEncryption,
        ISubscriptionStatusProvider subscriptionStatusProvider
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _auditService = auditService;
        _securityOptions = securityOptions.Value;
        _l = localizer;
        _mapper = mapper;
        _idEncryption = idEncryption;
        _subscriptionStatusProvider = subscriptionStatusProvider;
    }

    public async Task<Result<Verify2FAResult>> Handle(
        Verify2FACommand request,
        CancellationToken ct
    )
    {
        // Decrypt TenantId for deterministic tenant-aware resolution
        Guid? requestedTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            requestedTenantId = _idEncryption.Decrypt(request.TenantId);
            if (requestedTenantId == Guid.Empty) requestedTenantId = null;
        }

        // Find admin using deterministic tenant-aware resolution
        // Same isolation as login handler: root domain → system admins only, subdomain → tenant admins only
        var admin = await _adminRepository.GetByIdentifierForLoginAsync(request.Identifier, requestedTenantId, ct);
        if (admin == null)
        {
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // Check tenant suspension FIRST (before IsActive)
        // Suspension deactivates all admins, so show the real reason instead of generic "account deactivated"
        if (admin.Tenant != null && admin.Tenant.IsSuspended)
        {
            var isCanceled = admin.Tenant.SuspensionType == "Canceled";
            var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        // Block deactivated admins
        if (!admin.IsActive)
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        // Check if locked out
        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(ErrorCodes.AccountLocked, _l["auth.accountLocked"]);
        }

        // Verify password again for security
        if (!_passwordHasher.Verify(request.Password, admin.PasswordHash))
        {
            admin.FailedLoginAttempts++;
            if (admin.FailedLoginAttempts >= _securityOptions.MaxFailedAttempts)
            {
                admin.LockoutEnd = DateTime.UtcNow.AddMinutes(_securityOptions.LockoutMinutes);
            }
            await _unitOfWork.SaveChangesAsync(ct);
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // Check if 2FA is enabled
        if (!admin.IsTwoFactorEnabled || string.IsNullOrEmpty(admin.TwoFactorSecret))
        {
            return Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"]);
        }

        var isBackupCode = false;

        // 1. Try TOTP code first
        if (!_tfaService.VerifyCode(admin.TwoFactorSecret, request.TwoFactorCode))
        {
            // 2. Fallback: Try valid backup code
            var backupCodes = !string.IsNullOrEmpty(admin.BackupCodesJson)
                ? System.Text.Json.JsonSerializer.Deserialize<List<string>>(admin.BackupCodesJson)
                : null;

            if (backupCodes != null)
            {
                var inputHash = _tfaService.HashBackupCode(request.TwoFactorCode);
                if (backupCodes.Contains(inputHash))
                {
                    // Valid backup code!
                    // Remove it (consume it)
                    backupCodes.Remove(inputHash);
                    admin.BackupCodesJson = System.Text.Json.JsonSerializer.Serialize(backupCodes);
                    isBackupCode = true;
                }
            }

            // If neither TOTP nor Backup code worked
            if (!isBackupCode)
            {
                return Error.Validation(
                    ErrorCodes.TwoFactorInvalidCode,
                    _l["twoFactor.invalidCode"]
                );
            }
        }

        // Only track TOTP replay if we actually used a TOTP code (not a backup code)
        if (!isBackupCode)
        {
            // Prevent code reuse within 60 seconds for TOTP
            var hashedCode = _tfaService.HashCode(request.TwoFactorCode);
            if (admin.LastTwoFactorCodeUsedAt.HasValue)
            {
                var timeSinceLastUse = DateTime.UtcNow - admin.LastTwoFactorCodeUsedAt.Value;
                if (timeSinceLastUse.TotalSeconds < 60 && admin.LastTwoFactorCodeUsed == hashedCode)
                {
                    return Error.Validation(
                        ErrorCodes.TwoFactorCodeAlreadyUsed,
                        _l["twoFactor.codeAlreadyUsed"]
                    );
                }
            }

            // Track code usage
            admin.LastTwoFactorCodeUsed = hashedCode;
            admin.LastTwoFactorCodeUsedAt = DateTime.UtcNow;
        }

        // Get admin with roles for token generation
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles == null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        // Extract security data using the shared service
        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);

        // Prime the server-side permission cache
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        // Generate lean JWT (identity claims only — includes mcp claim if forced change needed)
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        // Create refresh token entity
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // Update admin login info
        admin.LastLoginAt = DateTime.UtcNow;
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;

        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogLoginAttemptAsync(
            admin.Username,
            true,
            true, // isAdmin
            null, // no error
            ct
        );

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(adminWithRoles);

        // Enrich with subscription status for tenant admins (same as login handler)
        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;

        if (admin.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value, ct);
            if (subInfo != null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        return new Verify2FAResult(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            UserProfile: userProfile,
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName
        );
    }
}
