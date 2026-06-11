
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Core.Application.Common;

namespace API.Controllers;

/// <summary>
/// OIDC Client endpoints for SSO login.
/// Public endpoints — no authentication required.
/// Used by both Admin and User login pages to initiate and handle SSO login.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/oidc")]
[BelongsToModule("Auth")]
public class OidcClientController : ControllerBase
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
    private readonly ILocalizer _l;

    public OidcClientController(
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
        _l = localizer;
    }

    /// <summary>
    /// Get available login providers for the admin login page.
    /// Returns providers enabled for admins in the current tenant scope.
    /// No secrets or internal configuration are exposed.
    /// </summary>
    [HttpGet("providers/admin")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAdminProviders(
        [FromQuery] string? tenantId = null,
        [FromQuery] string mode = "inherit")
    {
        // Decrypt the encrypted tenant ID from the frontend
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            var parsed = _idEncryption.Decrypt(tenantId);
            if (parsed != Guid.Empty)
                decryptedTenantId = parsed;
        }

        var providers = await _idpRepository.GetEnabledForAdminsAsync(decryptedTenantId, mode);

        var result = providers.Select(p => new
        {
            Id = _idEncryption.Encrypt(p.Id),
            p.Name,
            p.Slug,
            p.Protocol,
            p.IconUrl,
            p.ButtonColor,
            p.ButtonLabel,
            p.DisplayOrder,
        });

        return Ok(result);
    }

    /// <summary>
    /// Get available login providers for the user login page.
    /// Returns providers enabled for users in the current tenant scope.
    /// </summary>
    [HttpGet("providers/user")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserProviders(
        [FromQuery] string? tenantId = null,
        [FromQuery] string mode = "inherit")
    {
        // Decrypt the encrypted tenant ID from the frontend
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            var parsed = _idEncryption.Decrypt(tenantId);
            if (parsed != Guid.Empty)
                decryptedTenantId = parsed;
        }

        var providers = await _idpRepository.GetEnabledForUsersAsync(decryptedTenantId, mode);

        var result = providers.Select(p => new
        {
            Id = _idEncryption.Encrypt(p.Id),
            p.Name,
            p.Slug,
            p.Protocol,
            p.IconUrl,
            p.ButtonColor,
            p.ButtonLabel,
            p.DisplayOrder,
        });

        return Ok(result);
    }

    /// <summary>
    /// Initiate SSO login — generates the authorization URL.
    /// The frontend should redirect the user to the returned URL.
    /// </summary>
    [HttpPost("challenge")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Challenge([FromBody] OidcChallengeRequest request)
    {
        try
        {
            var providerIdGuid = _idEncryption.Decrypt(request.ProviderId);
            var callbackUrl =
                request.RedirectUri
                ?? $"{Request.Scheme}://{Request.Host}/api/v1/auth/oidc/callback";

            var result = await _oidcClientService.CreateChallengeAsync(providerIdGuid, callbackUrl);

            return Ok(
                new
                {
                    authorizationUrl = result.AuthorizationUrl,
                    codeVerifier = result.CodeVerifier,
                    state = result.State,
                }
            );
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Handle SSO callback — exchanges the auth code for user information,
    /// finds or links the admin/user, and generates a JWT session.
    /// </summary>
    [HttpPost("callback")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Callback([FromBody] OidcCallbackRequest request)
    {
        try
        {
            var providerIdGuid = _idEncryption.Decrypt(request.ProviderId);
            var callbackUrl =
                request.RedirectUri
                ?? $"{Request.Scheme}://{Request.Host}/api/v1/auth/oidc/callback";

            // Exchange auth code for user info from external IdP
            var userInfo = await _oidcClientService.HandleCallbackAsync(
                providerIdGuid,
                request.Code,
                request.CodeVerifier,
                callbackUrl
            );

            // Find existing external login by provider + subject
            var externalLogin = await _externalLoginRepository.GetByProviderAsync(
                userInfo.ProviderName,
                userInfo.Subject
            );

            if (externalLogin == null)
            {
                if (string.IsNullOrEmpty(userInfo.Email))
                {
                    return BadRequest(new { error = _l["sso.missingClaims"] });
                }

                // Auto-link: check if Admin(s) exist with this email (multi-workspace aware)
                var allMatchingAdmins = await _adminRepository.FindByEmailAcrossTenantsAsync(userInfo.Email);
                var activeAdmins = allMatchingAdmins.Where(a => a.IsActive && a.IsAccountActivated).ToList();

                if (activeAdmins.Count > 0)
                {
                    // ── Multi-workspace: create ExternalLogin for ALL matching admin accounts ──
                    foreach (var matchedAdmin in activeAdmins)
                    {
                        var existsAlready = await _externalLoginRepository.GetByAdminAndProviderAsync(
                            matchedAdmin.Id, userInfo.ProviderName);
                        if (existsAlready is null)
                        {
                            await _externalLoginRepository.AddAsync(new global::Identity.Domain.Entities.ExternalLogin
                            {
                                AdminId = matchedAdmin.Id,
                                ProviderName = userInfo.ProviderName,
                                ProviderKey = userInfo.Subject,
                            });
                        }
                    }
                    await _unitOfWork.SaveChangesAsync(HttpContext.RequestAborted);

                    // If multiple workspaces found → return workspace picker
                    if (activeAdmins.Count > 1)
                    {
                        var workspaces = activeAdmins.Select(a => new
                        {
                            tenantId = a.TenantId.HasValue ? _idEncryption.Encrypt(a.TenantId.Value) : "",
                            tenantCode = a.Tenant?.Code ?? "",
                            tenantName = a.Tenant?.Name ?? (a.TenantId == null ? _l["auth.platformAdministration"] : "Unknown"),
                            logoUrl = a.Tenant?.Settings?.LogoUrl,
                            isPlatformAdmin = a.TenantId == null,
                            isActivated = a.IsAccountActivated,
                            isDisabled = false,
                            isPasswordVerified = true,  // SSO = credentials already verified
                        }).ToList();

                        return Ok(new
                        {
                            requiresWorkspaceSelection = true,
                            availableWorkspaces = workspaces,
                            providerName = userInfo.ProviderName,
                            email = userInfo.Email,
                            providerKey = userInfo.Subject,
                            identityProviderId = request.ProviderId,
                        });
                    }

                    // Single matching workspace — set externalLogin to proceed to JWT issuance
                    externalLogin = await _externalLoginRepository.GetByProviderAsync(
                        userInfo.ProviderName, userInfo.Subject);
                }
                else
                {
                    // Auto-link: check if a User exists with this email
                    var existingUser = await _userRepository.GetByEmailAsync(userInfo.Email);
                    if (existingUser != null)
                    {
                        externalLogin = new global::Identity.Domain.Entities.ExternalLogin
                        {
                            UserId = existingUser.Id,
                            ProviderName = userInfo.ProviderName,
                            ProviderKey = userInfo.Subject,
                        };
                        await _externalLoginRepository.AddAsync(externalLogin);
                        await _unitOfWork.SaveChangesAsync(HttpContext.RequestAborted);
                    }
                }

                // If still null, return explicit error for standard registration routing
                if (externalLogin == null)
                {
                    return NotFound(
                        new
                        {
                            error = "no_linked_account",
                            message = _l["sso.noLinkedAccount"],
                            providerName = userInfo.ProviderName,
                            email = userInfo.Email,
                            name = userInfo.Name,
                            providerKey = userInfo.Subject,
                            identityProviderId = request.ProviderId,
                        }
                    );
                }
            }

            // External login found — determine if it's admin or user
            // We now generate the actual JWT session tokens directly instead of returning IDs
            if (externalLogin.AdminId.HasValue)
            {
                var admin = await _adminRepository.GetWithRolesAsync(
                    externalLogin.AdminId.Value,
                    HttpContext.RequestAborted
                );
                if (admin == null)
                    return BadRequest(new { error = _l["auth.accountDeactivated"] });

                if (admin.Tenant != null && admin.Tenant.IsSuspended)
                    return BadRequest(new { error = _l["auth.tenantSuspended"] });

                if (!admin.IsActive)
                    return BadRequest(new { error = _l["auth.accountDeactivated"] });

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

                var refreshToken = new global::Identity.Domain.Entities.RefreshToken
                {
                    Id = Guid.NewGuid(),
                    AdminId = admin.Id,
                    Token = refreshTokenValue,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddDays(7),
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                };

                await _refreshTokenRepository.AddAsync(refreshToken);

                admin.LastLoginAt = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync(HttpContext.RequestAborted);

                // Query subscription status for tenant-scoped admins
                string? subscriptionStatus = null;
                string? gracePhase = null;
                string? editionName = null;
                if (admin.TenantId.HasValue)
                {
                    var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                        admin.TenantId.Value, HttpContext.RequestAborted);
                    if (subInfo != null)
                    {
                        subscriptionStatus = subInfo.Status;
                        gracePhase = subInfo.GracePhase;
                        editionName = subInfo.EditionName;
                    }
                }

                return Ok(
                    new
                    {
                        type = "admin",
                        accessToken = accessToken,
                        refreshToken = refreshTokenValue,
                        expiresAt = DateTime.UtcNow.AddHours(1),
                        providerName = userInfo.ProviderName,
                        email = userInfo.Email,
                        subscriptionStatus,
                        gracePhase,
                        editionName,
                    }
                );
            }
            else if (externalLogin.UserId.HasValue)
            {
                var user = await _userRepository.GetByIdAsync(
                    externalLogin.UserId.Value,
                    HttpContext.RequestAborted
                );
                if (user == null || !user.IsActive)
                    return BadRequest(new { error = _l["auth.accountDeactivated"] });

                var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username);
                var refreshTokenValue = _jwtService.GenerateRefreshToken();

                var refreshToken = new global::Identity.Domain.Entities.RefreshToken
                {
                    Id = Guid.NewGuid(),
                    UserId = user.Id,
                    Token = refreshTokenValue,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddDays(7),
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                };

                await _refreshTokenRepository.AddAsync(refreshToken);

                user.LastLoginAt = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync(HttpContext.RequestAborted);

                return Ok(
                    new
                    {
                        type = "user",
                        accessToken = accessToken,
                        refreshToken = refreshTokenValue,
                        expiresAt = DateTime.UtcNow.AddHours(1),
                        providerName = userInfo.ProviderName,
                        email = userInfo.Email,
                    }
                );
            }

            return BadRequest(new { error = _l["sso.invalidExternalLogin"] });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}

// ─── Request DTOs ────────────────────────────────────────

public record OidcChallengeRequest(string ProviderId, string? RedirectUri);

public record OidcCallbackRequest(
    string ProviderId,
    string Code,
    string CodeVerifier,
    string State,
    string? RedirectUri
);
