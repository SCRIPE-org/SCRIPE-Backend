using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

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
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IAuditService _auditService;
    private readonly SecurityOptions _securityOptions;

    public Verify2FACommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        IJwtService jwtService,
        ITfaService tfaService,
        IUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IAuditService auditService,
        IOptions<SecurityOptions> securityOptions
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
    }

    public async Task<Result<Verify2FAResult>> Handle(
        Verify2FACommand request,
        CancellationToken ct
    )
    {
        // Find admin by username
        var admin = await _adminRepository.GetByUsernameAsync(request.Username, ct);
        if (admin == null)
        {
            return Error.Unauthorized("Invalid credentials");
        }

        // Block deactivated admins
        if (!admin.IsActive)
        {
            return Error.Unauthorized("Account is deactivated");
        }

        // Check if locked out
        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized($"Account is locked until {admin.LockoutEnd:g}");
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
            return Error.Unauthorized("Invalid credentials");
        }

        // Check if 2FA is enabled
        if (!admin.IsTwoFactorEnabled || string.IsNullOrEmpty(admin.TwoFactorSecret))
        {
            return Error.Validation("2FA is not enabled for this account");
        }

        // Verify TOTP code
        if (!_tfaService.VerifyCode(admin.TwoFactorSecret, request.TwoFactorCode))
        {
            return Error.Validation("Invalid 2FA code");
        }

        // Prevent code reuse within 60 seconds
        var hashedCode = _tfaService.HashCode(request.TwoFactorCode);
        if (admin.LastTwoFactorCodeUsedAt.HasValue)
        {
            var timeSinceLastUse = DateTime.UtcNow - admin.LastTwoFactorCodeUsedAt.Value;
            if (timeSinceLastUse.TotalSeconds < 60 && admin.LastTwoFactorCodeUsed == hashedCode)
            {
                return Error.Validation("2FA code already used. Please wait for a new code.");
            }
        }

        // Track code usage
        admin.LastTwoFactorCodeUsed = hashedCode;
        admin.LastTwoFactorCodeUsedAt = DateTime.UtcNow;

        // Get admin with roles for token generation
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles == null)
            return Error.Unauthorized("Admin not found");

        // Extract security data using the shared service
        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);

        // Prime the server-side permission cache
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes
        );

        // Generate lean JWT (identity claims only)
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath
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
            IsActive = true,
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

        return new Verify2FAResult(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1)
        );
    }
}
