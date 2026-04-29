using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;
using AutoMapper;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for admin login command.
/// Generates a lean JWT token and primes the server-side permission cache.
/// </summary>
public sealed class AdminLoginCommandHandler : ICommandHandler<AdminLoginCommand, TokenResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecurityOptions _securityOptions;
    private readonly IAuditService _auditService;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ILocalizer _l;
    private readonly IMapper _mapper;
    private readonly ILogger<AdminLoginCommandHandler> _logger;

    public AdminLoginCommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdEncryptionService idEncryption,
        IOptions<SecurityOptions> securityOptions,
        IAuditService auditService,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ILocalizer localizer,
        IMapper mapper,
        ILogger<AdminLoginCommandHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _idEncryption = idEncryption;
        _securityOptions = securityOptions.Value;
        _auditService = auditService;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _l = localizer;
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<Result<TokenResponse>> Handle(AdminLoginCommand request, CancellationToken ct)
    {
        var totalSw = Stopwatch.StartNew();
        var sw = new Stopwatch();
        Guid? requestedTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            requestedTenantId = _idEncryption.Decrypt(request.TenantId);
            if (requestedTenantId == Guid.Empty) requestedTenantId = null;
        }

        // Find admin by username or email using deterministic tenant-aware resolution
        // This inherently enforces strict domain isolation:
        // - Root domain (TenantId = null) ONLY finds System Admins
        // - Subdomain (TenantId = X) ONLY finds Tenant X Admins
        sw.Start();
        var admin = await _adminRepository.GetByIdentifierForLoginAsync(request.Identifier, requestedTenantId, ct);
        sw.Stop();
        var dbQueryMs = sw.ElapsedMilliseconds;
        if (admin == null)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "User not found or does not belong to this domain",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // Check if tenant is suspended/canceled FIRST (before IsActive check)
        // because suspension deactivates all admins, so we want users to see
        // the real reason instead of generic "account deactivated"
        if (admin.Tenant != null && admin.Tenant.IsSuspended)
        {
            var isCanceled = admin.Tenant.SuspensionType == "Canceled";
            var reason = admin.Tenant.SuspensionReason;
            var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
            var message = string.IsNullOrEmpty(reason) ? _l[locKey] : $"{_l[locKey]} — {reason}";

            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                $"Tenant is {admin.Tenant.SuspensionType}: {reason}",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, message);
        }

        // Block deactivated admins from logging in
        if (!admin.IsActive)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Account deactivated",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        // Block admins who haven't completed account setup
        if (!admin.IsAccountActivated)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Account not yet activated",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountNotActivated"]);
        }

        // Check if locked out
        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                $"Account locked until {admin.LockoutEnd:g}",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountLocked, _l["auth.accountLocked"]);
        }

        // Verify password
        sw.Restart();
        var isPasswordValid = _passwordHasher.Verify(request.Password, admin.PasswordHash);
        sw.Stop();
        var pwdHashMs = sw.ElapsedMilliseconds;

        if (!isPasswordValid)
        {
            // Record failed attempt
            admin.FailedLoginAttempts++;
            var wasLocked = false;
            if (admin.FailedLoginAttempts >= _securityOptions.MaxFailedAttempts)
            {
                admin.LockoutEnd = DateTime.UtcNow.AddMinutes(_securityOptions.LockoutMinutes);
                wasLocked = true;
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.AccountLocked,
                    $"Admin '{request.Identifier}' locked after {admin.FailedLoginAttempts} failed attempts",
                    ct
                );
            }
            await _unitOfWork.SaveChangesAsync(ct);
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                wasLocked ? "Account locked" : "Invalid password",
                ct
            );

            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // Check if 2FA is enabled - return challenge instead of tokens
        if (admin.IsTwoFactorEnabled)
        {
            return new TokenResponse(
                AccessToken: null!,
                RefreshToken: null!,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true
            );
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

        sw.Restart();
        // Generate lean JWT (identity claims only — includes mcp claim if forced change needed)
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        sw.Stop();
        var tokenGenMs = sw.ElapsedMilliseconds;

        // Create refresh token entity
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // Update admin login info
        admin.LastLoginAt = DateTime.UtcNow;
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;

        await _unitOfWork.SaveChangesAsync(ct);

        // Fire-and-forget: don't block login response for audit write
        _ = _auditService.LogLoginAttemptAsync(
            request.Identifier,
            true,
            true,
            null,
            CancellationToken.None
        );

        // ── GAP-D: Enrich login response with subscription status for tenant admins ──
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

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(adminWithRoles);

        totalSw.Stop();
        if (totalSw.ElapsedMilliseconds > 2000)
        {
            _logger.LogWarning("Admin login took abnormally long: {TotalMs}ms (DB: {DbMs}ms, Pwd: {PwdMs}ms, Token: {TokenMs}ms) for identifier {Identifier}",
                totalSw.ElapsedMilliseconds, dbQueryMs, pwdHashMs, tokenGenMs, request.Identifier);
        }

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile
        );
    }
}
