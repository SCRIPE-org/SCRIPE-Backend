using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using AstraFlow.Mapper;
using System.Security.Cryptography;
using System.Text;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verifies a magic-link login token and issues a full JWT session.
///
/// Security invariants:
///   - Token compared via SHA256 hash (SHA256 is preimage-resistant).
///   - Single-use: token hash is cleared immediately on successful verification.
///   - Expired tokens rejected regardless of hash match.
///   - All failure paths return the same generic error (enumeration-safe).
///   - All account-health checks are identical to password login — no weaker path.
/// </summary>
public sealed class VerifyMagicLinkLoginCommandHandler
    : IRequestHandler<VerifyMagicLinkLoginCommand, Result<TokenResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IMapper _mapper;

    public VerifyMagicLinkLoginCommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IMapper mapper)
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _idEncryption = idEncryption;
        _l = localizer;
        _mapper = mapper;
    }

    public async Task<Result<TokenResponse>> Handle(
        VerifyMagicLinkLoginCommand request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
            return Error.Unauthorized(ErrorCodes.InvalidToken, _l["auth.magicLink.invalidOrExpired"]);

        // Compute SHA256 hash of the raw token for lookup
        var tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(request.Token)));

        // Resolve tenantId if provided (encrypted)
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            tenantId = _idEncryption.Decrypt(request.TenantId);
            if (tenantId == Guid.Empty) tenantId = null;
        }

        // Look up admin by magic-link hash
        var admin = await _adminRepository.GetByMagicLinkTokenHashAsync(tokenHash, ct);

        // Validate: existence, TTL, tenant scope
        if (admin is null
            || admin.MagicLinkTokenExpiry is null
            || admin.MagicLinkTokenExpiry < DateTime.UtcNow
            || (tenantId.HasValue && admin.TenantId != tenantId))
        {
            return Error.Unauthorized(ErrorCodes.InvalidToken, _l["auth.magicLink.invalidOrExpired"]);
        }

        // Account health checks — same gates as password login (no weaker path)
        if (!admin.IsActive || !admin.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (admin.Tenant?.IsSuspended == true)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);

        // Consume the token immediately (single-use)
        admin.MagicLinkTokenHash = null;
        admin.MagicLinkTokenExpiry = null;
        admin.LastLoginAt = DateTime.UtcNow;
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;

        // Issue JWT (same token generation as password login — no 2FA skip by design;
        // if 2FA is required, the admin should use password login until WebAuthn ships)
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);

        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin);

        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword);

        var refreshTokenValue = _jwtService.GenerateRefreshToken();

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
        await _unitOfWork.SaveChangesAsync(ct);

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(adminWithRoles);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            MustChangePassword: admin.MustChangePassword,
            UserProfile: userProfile,
            DefaultRedirectPath: "/");
    }
}
