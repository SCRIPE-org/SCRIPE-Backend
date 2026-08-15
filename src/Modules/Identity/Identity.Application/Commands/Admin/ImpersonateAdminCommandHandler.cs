using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for admin impersonation.
/// Generates full token pair (access + refresh) so CookieAuthMiddleware
/// can set the refresh token as httpOnly cookie, making impersonation
/// survive page reloads.
/// </summary>
public sealed class ImpersonateAdminCommandHandler
    : IRequestHandler<ImpersonateAdminCommand, Result<TokenResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ILocalizer _l;

    public ImpersonateAdminCommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ICurrentUser currentUser,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdentityUnitOfWork unitOfWork,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _currentUser = currentUser;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _unitOfWork = unitOfWork;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _l = localizer;
    }

    public async Task<Result<TokenResponse>> Handle(
        ImpersonateAdminCommand request,
        CancellationToken ct
    )
    {
        // 1. Validate Target Admin
        var decryptedIdOrNull = _idEncryption.TryDecrypt(request.AdminId);
        if (decryptedIdOrNull is null)
        {
            return Error.NotFound(ErrorCodes.InvalidId, _l["entity.invalidId", new { entity = _l.Entity("admin") }]);
        }
        var decryptedId = decryptedIdOrNull.Value;

        // Use GetWithRolesAsync to ensure permissions can be generated
        var admin = await _adminRepository.GetWithRolesAsync(decryptedId, ct);

        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Security: Prevent accessing admins from other tenants (IDOR protection)
        if (_currentUser.TenantId.HasValue && admin.TenantId != _currentUser.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin")); // Mask existence
        }

        if (!admin.IsActive)
        {
            return Error.Validation(
                ErrorCodes.AdminCannotImpersonate,
                _l["admin.cannotImpersonateInactive"]
            );
        }

        // 2. Extract token data using the shared security service
        var tokenData = _adminSecurityService.ExtractTokenData(admin);

        // 3. Prime the permission cache for the impersonated admin
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        // 4. Generate lean JWT (identity claims only)
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath
        );

        // 5. Generate refresh token and persist
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        var impersonatorId = _currentUser.Id;

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            ImpersonatorAdminId = impersonatorId != Guid.Empty ? impersonatorId : null,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(8), // Shorter expiry for impersonation
            DeviceInfo = _currentUser.UserAgent ?? "Impersonation",
            IpAddress = _currentUser.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // 6. Log Audit Event
        var impersonatorName = _currentUser.Username;

        await _auditService.WriteLogAsync(
            new AuditLog
            {
                EventType = "Impersonate",
                EntityType = "Admin",
                EntityId = request.AdminId,
                Metadata =
                    $"{{ \"details\": \"Admin '{impersonatorName}' impersonated '{admin.Username}'\" }}",
                UserId = impersonatorId,
                Username = impersonatorName,
                IsAdmin = _currentUser.IsAdmin,
                Timestamp = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        // Query subscription status for the impersonated admin's tenant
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

        // 7. Return full TokenResponse for CookieAuthMiddleware
        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName
        );
    }
}
