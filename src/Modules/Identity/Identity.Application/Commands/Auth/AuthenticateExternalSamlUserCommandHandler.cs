using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for AuthenticateExternalSamlUserCommand.
/// </summary>
public sealed class AuthenticateExternalSamlUserCommandHandler
    : IRequestHandler<AuthenticateExternalSamlUserCommand, Result<SamlAuthResult>>
{
    private readonly IExternalLoginRepository _externalLoginRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly IIdentityProviderRepository _idpRepository;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthenticateExternalSamlUserCommandHandler"/> class.
    /// </summary>
    public AuthenticateExternalSamlUserCommandHandler(
        IExternalLoginRepository externalLoginRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdentityUnitOfWork unitOfWork,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        IIdentityProviderRepository idpRepository,
        ILocalizer localizer
    )
    {
        _externalLoginRepository = externalLoginRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _unitOfWork = unitOfWork;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _idpRepository = idpRepository;
        _l = localizer;
    }

    /// <summary>
    /// Handles the authenticate external saml user operation.
    /// </summary>
    public async Task<Result<SamlAuthResult>> Handle(
        AuthenticateExternalSamlUserCommand request,
        CancellationToken ct
    )
    {
        // Load the provider to get the ProviderName
        var provider = await _idpRepository.GetByIdAsync(request.ProviderId, ct);
        if (provider == null || !provider.IsActive)
        {
            return Result.Failure<SamlAuthResult>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("provider"))
            );
        }
        var providerName = provider.Name;

        // 1. Find existing External Login mapping
        var externalLogin = await _externalLoginRepository.GetByProviderAsync(
            providerName,
            request.Subject,
            ct
        );

        // 2. Auto-Linking Engine
        if (externalLogin == null)
        {
            // Scope the auto-link search to the tenant that registered this Identity
            // Provider. provider.TenantId is null only for system-wide providers, which
            // are creatable only by an already-trusted platform admin
            // (CreateIdentityProviderCommandHandler stamps TenantId from the caller's own
            // ICurrentUser.TenantId, never client-supplied) — so the broader search that
            // GetByEmailAsync falls back to when tenantId is null is safe in that case. A
            // tenant-registered custom IdP must never resolve to an account outside its
            // own tenant. See SCRIPE_System_Recovery_Master_Ledger.md SF-1.
            var existingAdmin = await _adminRepository.GetByEmailAsync(
                request.Email,
                provider.TenantId
            );
            var existingUser = await _userRepository.GetByEmailAsync(
                request.Email,
                provider.TenantId
            );

            if (existingAdmin != null || existingUser != null)
            {
                externalLogin = new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    ProviderName = providerName,
                    ProviderKey = request.Subject,
                    AdminId = existingAdmin?.Id,
                    UserId = existingUser?.Id,
                    LinkedAt = DateTime.UtcNow,
                };

                await _externalLoginRepository.AddAsync(externalLogin);
                await _unitOfWork.SaveChangesAsync(ct);
            }
            else
            {
                // No account found. Return a specific error code to signify redirection target
                return Result.Failure<SamlAuthResult>(
                    Error.Unauthorized("NO_LINKED_ACCOUNT", _l["sso.noLinkedAccount"])
                );
            }
        }

        // 3. Authenticate and Generate JWTs
        if (externalLogin.AdminId.HasValue)
        {
            var admin = await _adminRepository.GetWithRolesAsync(externalLogin.AdminId.Value, ct);
            if (admin == null)
            {
                return Result.Failure<SamlAuthResult>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );
            }

            if (admin.Tenant != null && admin.Tenant.IsSuspended)
            {
                var isCanceled = admin.Tenant.SuspensionType == "Canceled";
                var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
                return Result.Failure<SamlAuthResult>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey])
                );
            }

            if (!admin.IsActive)
            {
                return Result.Failure<SamlAuthResult>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );
            }

            var tokenData = _adminSecurityService.ExtractTokenData(admin);

            _permissionCache.PrimeCache(
                admin.Id,
                tokenData.Roles,
                tokenData.Permissions,
                tokenData.RestrictedFields,
                tokenData.PermissionScopes,
                tokenData.IsSystemProtectedAdmin
            );

            var accessToken = _jwtService.GenerateAdminToken(
                admin.Id,
                admin.Username,
                tokenData.TenantId,
                tokenData.HierarchyPath
            );
            var refreshTokenValue = _jwtService.GenerateRefreshToken();

            var refreshToken = new RefreshToken
            {
                Id = Guid.NewGuid(),
                AdminId = admin.Id,
                Token = refreshTokenValue,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                IpAddress = request.IpAddress,
            };

            await _refreshTokenRepository.AddAsync(refreshToken);

            admin.LastLoginAt = DateTime.UtcNow;
            await _unitOfWork.SaveChangesAsync(ct);

            // Query subscription status for tenant-scoped admins
            string? subscriptionStatus = null;
            string? gracePhase = null;
            string? editionName = null;

            if (admin.TenantId.HasValue)
            {
                var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                    admin.TenantId.Value,
                    ct
                );
                if (subInfo != null)
                {
                    subscriptionStatus = subInfo.Status;
                    gracePhase = subInfo.GracePhase;
                    editionName = subInfo.EditionName;
                }
            }

            return new SamlAuthResult(
                AccessToken: accessToken,
                RefreshToken: refreshTokenValue,
                Type: "admin",
                SubscriptionStatus: subscriptionStatus,
                GracePhase: gracePhase,
                EditionName: editionName
            );
        }
        else if (externalLogin.UserId.HasValue)
        {
            var user = await _userRepository.GetByIdAsync(externalLogin.UserId.Value, ct);
            if (user == null || !user.IsActive)
            {
                return Result.Failure<SamlAuthResult>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );
            }

            var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username);
            var refreshTokenValue = _jwtService.GenerateRefreshToken();

            var refreshToken = new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Token = refreshTokenValue,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                IpAddress = request.IpAddress,
            };

            await _refreshTokenRepository.AddAsync(refreshToken);

            user.LastLoginAt = DateTime.UtcNow;
            await _unitOfWork.SaveChangesAsync(ct);

            return new SamlAuthResult(
                AccessToken: accessToken,
                RefreshToken: refreshTokenValue,
                Type: "user",
                SubscriptionStatus: null,
                GracePhase: null,
                EditionName: null
            );
        }

        return Result.Failure<SamlAuthResult>(
            Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["sso.invalidExternalLogin"])
        );
    }
}
