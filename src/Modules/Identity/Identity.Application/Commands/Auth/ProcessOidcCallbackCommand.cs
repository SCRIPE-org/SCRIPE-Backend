// FILE-EXCEPTION: file length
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
/// Defines utility methods and parameters for the Oidc Workspace Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record OidcWorkspaceDto(
    string TenantId,
    string TenantCode,
    string TenantName,
    string? LogoUrl,
    bool IsPlatformAdmin,
    bool IsActivated,
    bool IsDisabled,
    bool IsPasswordVerified
);

/// <summary>
/// Defines utility methods and parameters for the Oidc Auth Result component within the identity, billing, or system layers.
/// </summary>
public sealed record OidcAuthResult(
    bool RequiresWorkspaceSelection,
    bool NoLinkedAccount = false,
    IReadOnlyList<OidcWorkspaceDto>? AvailableWorkspaces = null,
    string? Token = null,
    string? Type = null, // "admin" or "user"
    string? AccessToken = null,
    string? RefreshToken = null,
    DateTime? ExpiresAt = null,
    string? ProviderName = null,
    string? Email = null,
    string? Name = null,
    string? ProviderKey = null,
    string? IdentityProviderId = null,
    string? SubscriptionStatus = null,
    string? GracePhase = null,
    string? EditionName = null
);

/// <summary>
/// Command payload record used to execute state changes for process oidc callback command.
/// Contains fields such as ProviderId, Code, CodeVerifier, State.
/// </summary>
public sealed record ProcessOidcCallbackCommand(
    string ProviderId, // Encrypted
    string Code,
    string CodeVerifier,
    string State,
    string CallbackUrl,
    string? IpAddress
) : ICommand<OidcAuthResult>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessOidcCallback"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessOidcCallbackCommandHandler
    : IRequestHandler<ProcessOidcCallbackCommand, Result<OidcAuthResult>>
{
    private readonly IOidcClientService _oidcClientService;
    private readonly IIdentityProviderRepository _idpRepository;
    private readonly IExternalLoginRepository _externalLoginRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ICacheService _cache;
    private readonly ILocalizer _l;

    public ProcessOidcCallbackCommandHandler(
        IOidcClientService oidcClientService,
        IIdentityProviderRepository idpRepository,
        IExternalLoginRepository externalLoginRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ICacheService cache,
        ILocalizer localizer
    )
    {
        _oidcClientService = oidcClientService;
        _idpRepository = idpRepository;
        _externalLoginRepository = externalLoginRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _cache = cache;
        _l = localizer;
    }

    public async Task<Result<OidcAuthResult>> Handle(
        ProcessOidcCallbackCommand request,
        CancellationToken ct
    )
    {
        try
        {
            var providerIdGuid = _idEncryption.TryDecrypt(request.ProviderId);
            if (providerIdGuid is null)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(
                        ErrorCodes.InvalidId,
                        _l["entity.invalidId", new { entity = _l.Entity("identityProvider") }]
                    )
                );
            }

            // Exchange auth code for user info from external IdP
            var userInfo = await _oidcClientService.HandleCallbackAsync(
                providerIdGuid.Value,
                request.Code,
                request.CodeVerifier,
                request.CallbackUrl
            );

            if (string.IsNullOrEmpty(userInfo.Email))
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["sso.missingClaims"])
                );
            }

            // Find existing external logins or admins by email (multi-workspace aware).
            // Scoped to the tenant that registered this Identity Provider — userInfo.TenantId
            // is null only for system-wide providers (platform-admin-only to create: see
            // CreateIdentityProviderCommandHandler, which stamps TenantId from the caller's
            // own ICurrentUser.TenantId, never client-supplied), so the broader cross-tenant
            // multi-workspace search below is legitimate only in that case. A tenant-registered
            // custom OIDC provider must never resolve to an account outside its own tenant.
            // See SCRIPE_System_Recovery_Master_Ledger.md SF-1.
            List<Identity.Domain.Entities.Admin> activeAdmins;
            if (userInfo.TenantId.HasValue)
            {
                var scopedAdmin = await _adminRepository.GetByEmailAsync(
                    userInfo.Email,
                    userInfo.TenantId,
                    ct
                );
                activeAdmins = scopedAdmin is { IsActive: true, IsAccountActivated: true }
                    ? [scopedAdmin]
                    : [];
            }
            else
            {
                var allMatchingAdmins = await _adminRepository.FindByEmailAcrossTenantsAsync(
                    userInfo.Email,
                    ct
                );
                activeAdmins = allMatchingAdmins
                    .Where(a => a.IsActive && a.IsAccountActivated)
                    .ToList();
            }

            ExternalLogin? externalLogin = null;

            if (activeAdmins.Count > 0)
            {
                // Ensure ExternalLogin exists for ALL matching active admin accounts
                foreach (var matchedAdmin in activeAdmins)
                {
                    var existsAlready = await _externalLoginRepository.GetByAdminAndProviderAsync(
                        matchedAdmin.Id,
                        userInfo.ProviderName,
                        ct
                    );
                    if (existsAlready is null)
                    {
                        await _externalLoginRepository.AddAsync(
                            new ExternalLogin
                            {
                                AdminId = matchedAdmin.Id,
                                ProviderName = userInfo.ProviderName,
                                ProviderKey = userInfo.Subject,
                                Email = userInfo.Email,
                                DisplayName = userInfo.Name,
                                LinkedAt = DateTime.UtcNow,
                            },
                            ct
                        );
                    }
                }
                await _unitOfWork.SaveChangesAsync(ct);

                // If multiple workspaces found → return workspace picker
                if (activeAdmins.Count > 1)
                {
                    var tempToken = Guid.NewGuid().ToString("N");
                    var cacheKey = $"sso-login-selection:{tempToken}";

                    // SsoTempLoginData is defined in OidcClientController.cs, but let's define it inside DTOs or project namespace
                    await _cache.SetAsync(
                        cacheKey,
                        new SsoTempLoginData
                        {
                            Email = userInfo.Email,
                            ProviderName = userInfo.ProviderName,
                            ProviderKey = userInfo.Subject,
                            ProviderId = request.ProviderId,
                        },
                        TimeSpan.FromMinutes(15),
                        ct
                    );

                    var workspaces = activeAdmins
                        .Select(a => new OidcWorkspaceDto(
                            TenantId: a.TenantId.HasValue
                                ? _idEncryption.Encrypt(a.TenantId.Value)
                                : "",
                            TenantCode: a.Tenant?.Code ?? "",
                            TenantName: a.Tenant?.Name
                                ?? (
                                    a.TenantId == null
                                        ? _l["auth.platformAdministration"]
                                        : "Unknown"
                                ),
                            LogoUrl: a.Tenant?.Settings?.LogoUrl,
                            IsPlatformAdmin: a.TenantId == null,
                            IsActivated: a.IsAccountActivated,
                            IsDisabled: false,
                            IsPasswordVerified: true
                        ))
                        .ToList();

                    return new OidcAuthResult(
                        RequiresWorkspaceSelection: true,
                        AvailableWorkspaces: workspaces,
                        Token: tempToken,
                        ProviderName: userInfo.ProviderName,
                        Email: userInfo.Email,
                        ProviderKey: userInfo.Subject,
                        IdentityProviderId: request.ProviderId
                    );
                }

                // Single matching workspace — set externalLogin to proceed to JWT issuance
                externalLogin = await _externalLoginRepository.GetByAdminAndProviderAsync(
                    activeAdmins[0].Id,
                    userInfo.ProviderName,
                    ct
                );
            }
            else
            {
                // Auto-link: check if a User exists with this email, scoped to the provider's
                // own tenant for tenant-registered custom providers (see comment above).
                var existingUser = await _userRepository.GetByEmailAsync(
                    userInfo.Email,
                    userInfo.TenantId,
                    ct
                );
                if (existingUser != null)
                {
                    externalLogin = await _externalLoginRepository.GetByUserAndProviderAsync(
                        existingUser.Id,
                        userInfo.ProviderName,
                        ct
                    );
                    if (externalLogin == null)
                    {
                        externalLogin = new ExternalLogin
                        {
                            UserId = existingUser.Id,
                            ProviderName = userInfo.ProviderName,
                            ProviderKey = userInfo.Subject,
                            Email = userInfo.Email,
                            DisplayName = userInfo.Name,
                            LinkedAt = DateTime.UtcNow,
                        };
                        await _externalLoginRepository.AddAsync(externalLogin, ct);
                        await _unitOfWork.SaveChangesAsync(ct);
                    }
                }
            }

            // If still null, return explicit error for standard registration routing
            if (externalLogin == null)
            {
                return new OidcAuthResult(
                    RequiresWorkspaceSelection: false,
                    NoLinkedAccount: true,
                    ProviderName: userInfo.ProviderName,
                    Email: userInfo.Email,
                    Name: userInfo.Name,
                    ProviderKey: userInfo.Subject,
                    IdentityProviderId: request.ProviderId
                );
            }

            // External login found — determine if it's admin or user
            if (externalLogin.AdminId.HasValue)
            {
                var admin = await _adminRepository.GetWithRolesAsync(
                    externalLogin.AdminId.Value,
                    ct
                );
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

                if (!admin.IsActive)
                {
                    return Result.Failure<OidcAuthResult>(
                        Error.Validation(ErrorCodes.ValidationFailed, _l["auth.accountDeactivated"])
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

                await _refreshTokenRepository.AddAsync(refreshToken, ct);

                admin.LastLoginAt = DateTime.UtcNow;
                _adminRepository.Update(admin);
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

                return new OidcAuthResult(
                    RequiresWorkspaceSelection: false,
                    Type: "admin",
                    AccessToken: accessToken,
                    RefreshToken: refreshTokenValue,
                    ExpiresAt: DateTime.UtcNow.AddHours(1),
                    ProviderName: userInfo.ProviderName,
                    Email: userInfo.Email,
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
                    return Result.Failure<OidcAuthResult>(
                        Error.Validation(ErrorCodes.ValidationFailed, _l["auth.accountDeactivated"])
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

                await _refreshTokenRepository.AddAsync(refreshToken, ct);

                user.LastLoginAt = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync(ct);

                return new OidcAuthResult(
                    RequiresWorkspaceSelection: false,
                    Type: "user",
                    AccessToken: accessToken,
                    RefreshToken: refreshTokenValue,
                    ExpiresAt: DateTime.UtcNow.AddHours(1),
                    ProviderName: userInfo.ProviderName,
                    Email: userInfo.Email
                );
            }

            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["sso.invalidExternalLogin"])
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
