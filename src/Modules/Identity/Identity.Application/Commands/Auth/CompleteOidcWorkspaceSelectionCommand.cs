using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for complete oidc workspace selection command.
/// Contains fields such as Token, TenantId, IpAddress.
/// </summary>
public sealed record CompleteOidcWorkspaceSelectionCommand(
    string Token,
    string TenantId, // Encrypted
    string? IpAddress
) : ICommand<OidcAuthResult>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Executes the business operations for processing the <see cref="CompleteOidcWorkspaceSelection"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CompleteOidcWorkspaceSelectionCommandHandler
    : IRequestHandler<CompleteOidcWorkspaceSelectionCommand, Result<OidcAuthResult>>
{
    private readonly ICacheService _cache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminRepository _adminRepository;
    private readonly IExternalLoginRepository _externalLoginRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IJwtService _jwtService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ILocalizer _l;

    public CompleteOidcWorkspaceSelectionCommandHandler(
        ICacheService cache,
        IIdEncryptionService idEncryption,
        IAdminRepository adminRepository,
        IExternalLoginRepository externalLoginRepository,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IJwtService jwtService,
        IRefreshTokenRepository refreshTokenRepository,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ILocalizer localizer
    )
    {
        _cache = cache;
        _idEncryption = idEncryption;
        _adminRepository = adminRepository;
        _externalLoginRepository = externalLoginRepository;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _jwtService = jwtService;
        _refreshTokenRepository = refreshTokenRepository;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _l = localizer;
    }

    public async Task<Result<OidcAuthResult>> Handle(
        CompleteOidcWorkspaceSelectionCommand request,
        CancellationToken ct
    )
    {
        try
        {
            var cacheKey = $"sso-login-selection:{request.Token}";
            var loginData = await _cache.GetAsync<SsoTempLoginData>(cacheKey, ct);
            if (loginData == null)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["auth.sessionExpired"])
                );
            }

            Guid? targetTenantId = null;
            if (!string.IsNullOrEmpty(request.TenantId))
            {
                targetTenantId = _idEncryption.TryDecrypt(request.TenantId);
            }

            var allMatchingAdmins = await _adminRepository.FindByEmailAcrossTenantsAsync(
                loginData.Email,
                ct
            );
            var adminPartial = allMatchingAdmins.FirstOrDefault(a =>
                a.IsActive && a.IsAccountActivated && a.TenantId == targetTenantId
            );

            if (adminPartial == null)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["auth.accountDeactivated"])
                );
            }

            // Load roles & permissions using GetWithRolesAsync
            var admin = await _adminRepository.GetWithRolesAsync(adminPartial.Id, ct);

            if (admin == null)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["auth.accountDeactivated"])
                );
            }

            if (admin.Tenant != null && admin.Tenant.IsSuspended)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["auth.tenantSuspended"])
                );
            }

            // Link external login for this specific admin if it doesn't exist
            var existsAlready = await _externalLoginRepository.GetByAdminAndProviderAsync(
                admin.Id,
                loginData.ProviderName,
                ct
            );
            if (existsAlready is null)
            {
                var displayName = $"{admin.FirstName} {admin.LastName}".Trim();
                if (string.IsNullOrEmpty(displayName))
                {
                    displayName = admin.Username;
                }

                await _externalLoginRepository.AddAsync(
                    new ExternalLogin
                    {
                        AdminId = admin.Id,
                        ProviderName = loginData.ProviderName,
                        ProviderKey = loginData.ProviderKey,
                        Email = loginData.Email,
                        DisplayName = displayName,
                        LinkedAt = DateTime.UtcNow,
                    },
                    ct
                );
                await _unitOfWork.SaveChangesAsync(ct);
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

            await _refreshTokenRepository.AddAsync(refreshToken, ct);

            admin.LastLoginAt = DateTime.UtcNow;
            _adminRepository.Update(admin);
            await _unitOfWork.SaveChangesAsync(ct);

            // Remove from cache
            await _cache.RemoveAsync(cacheKey, ct);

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

            return new OidcAuthResult(
                RequiresWorkspaceSelection: false,
                Type: "admin",
                AccessToken: accessToken,
                RefreshToken: refreshTokenValue,
                ExpiresAt: DateTime.UtcNow.AddHours(1),
                ProviderName: loginData.ProviderName,
                Email: loginData.Email,
                SubscriptionStatus: subscriptionStatus,
                GracePhase: gracePhase,
                EditionName: editionName
            );
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, ex.Message)
            );
        }
    }
}
