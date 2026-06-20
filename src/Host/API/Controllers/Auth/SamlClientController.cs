
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Domain.Entities;
using global::Identity.Domain.Enums;
using global::Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Controller for handling SAML 2.0 Single Sign-On (SP-Initiated Flow).
/// Mirrors the exact logic in OidcClientController but utilizes XML AuthnRequests and Assertions.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/saml")]
[BelongsToModule("Auth")]
public class SamlClientController : ControllerBase
{
    private readonly ISamlClientService _samlClientService;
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

    public SamlClientController(
        ISamlClientService samlClientService,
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
        _samlClientService = samlClientService;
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
    /// Initiates the SAML SSO flow by generating an AuthnRequest and redirecting the user to the IdP.
    /// </summary>
    [HttpGet("login")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Login(
        [FromQuery] string providerId,
        [FromQuery] string? redirectUri
    )
    {
        if (string.IsNullOrEmpty(providerId))
            return BadRequest(new { error = _l.Required("providerId") });

        Guid? id = _idEncryption.TryDecrypt(providerId);
        if (id == null)
            return BadRequest(new { error = _l["sso.invalidProviderId"] });

        var provider = await _idpRepository.GetByIdAsync(id.Value, HttpContext.RequestAborted);
        if (provider == null || !provider.IsActive)
            return NotFound(new { error = _l.NotFound("provider") });

        if (provider.Protocol != AuthProvider.Saml.ToString().ToLower())
            return BadRequest(new { error = _l["sso.providerNotOidc"] });

        // Generate SAML binding (redirect) and execute it
        return await _samlClientService.CreateLoginRequestAsync(provider, redirectUri);
    }

    /// <summary>
    /// Assertion Consumer Service (ACS) Endpoint.
    /// The external IdP posts the XML SAML Assertion here after the user authenticates.
    /// Analyzes the assertion, links accounts, and issues SCRIPE JWT tokens.
    /// </summary>
    [HttpPost("acs/{providerId}")]
    [AllowAnonymous]
    public async Task<IActionResult> AssertionConsumerService(string providerId)
    {
        try
        {
            Guid? id = _idEncryption.TryDecrypt(providerId);
            if (id == null)
                return BadRequest(new { error = _l["sso.invalidProviderId"] });

            var provider = await _idpRepository.GetByIdAsync(id.Value, HttpContext.RequestAborted);
            if (provider == null || !provider.IsActive)
                return NotFound(new { error = _l.NotFound("provider") });

            // 1. Process and validate the SAML assertion
            var (principal, relayState) = await _samlClientService.ValidateAssertionAsync(
                provider,
                Request
            );

            // 2. Extract standard claims from the validated principal
            var email =
                principal.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
                ?? principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            var name = principal.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? email;

            // NameIdentifier (NameID) is usually the robust unique subject identifier in SAML
            var subject = principal
                .FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)
                ?.Value;

            if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(email))
            {
                return BadRequest(new { error = _l["sso.missingClaims"] });
            }

            // 3. Find existing External Login mapping
            var externalLogin = await _externalLoginRepository.GetByProviderAsync(
                provider.Name,
                subject,
                HttpContext.RequestAborted
            );

            // 4. Auto-Linking Engine
            if (externalLogin == null)
            {
                var existingAdmin = await _adminRepository.GetByEmailAsync(email);
                var existingUser = await _userRepository.GetByEmailAsync(email);

                if (existingAdmin != null || existingUser != null)
                {
                    externalLogin = new ExternalLogin
                    {
                        Id = Guid.NewGuid(),
                        ProviderName = provider.Name,
                        ProviderKey = subject,
                        AdminId = existingAdmin?.Id,
                        UserId = existingUser?.Id,
                        LinkedAt = DateTime.UtcNow,
                    };

                    await _externalLoginRepository.AddAsync(externalLogin);
                    await _unitOfWork.SaveChangesAsync(HttpContext.RequestAborted);
                }
                else
                {
                    // No account found. For SAML ACS, typically you redirect to a frontend error page
                    // Since ACS requires an HTTP POST redirect (rather than an XHR response),
                    // we must redirect to the frontend with an error param if relayState is a frontend URL
                    var errorUrl = string.IsNullOrEmpty(relayState) ? "/login" : relayState;
                    return Redirect($"{errorUrl}?error=no_linked_account_saml");
                }
            }

            // 5. Authenticate and Generate JWTs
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
                var subParams = "";
                if (admin.TenantId.HasValue)
                {
                    var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                        admin.TenantId.Value, HttpContext.RequestAborted);
                    if (subInfo != null)
                    {
                        subParams += $"&subscription_status={Uri.EscapeDataString(subInfo.Status)}";
                        if (subInfo.GracePhase != null)
                            subParams += $"&grace_phase={Uri.EscapeDataString(subInfo.GracePhase)}";
                        if (subInfo.EditionName != null)
                            subParams += $"&edition_name={Uri.EscapeDataString(subInfo.EditionName)}";
                    }
                }

                // For SAML, the ACS receives an HTTP POST from the external IdP directly to the backend.
                // We MUST redirect back to the Next.js frontend, conveying the tokens.
                // Security standard: Short-lived secure drop, or URL hash fragment.
                var successUrl = string.IsNullOrEmpty(relayState)
                    ? "/sso/saml/callback"
                    : relayState;
                return Redirect(
                    $"{successUrl}?access_token={accessToken}&refresh_token={refreshTokenValue}&type=admin{subParams}"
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

                var successUrl = string.IsNullOrEmpty(relayState)
                    ? "/sso/saml/callback"
                    : relayState;
                return Redirect(
                    $"{successUrl}?access_token={accessToken}&refresh_token={refreshTokenValue}&type=user"
                );
            }

            return BadRequest(new { error = _l["sso.invalidExternalLogin"] });
        }
        catch (Exception)
        {
            var errorUrl = string.IsNullOrEmpty(Request.Form["RelayState"])
                ? "/login"
                : Request.Form["RelayState"].ToString();
            return Redirect($"{errorUrl}?error=saml_callback_failed");
        }
    }
}

public record SamlLoginRequest(string ProviderId, string? RedirectUri);
