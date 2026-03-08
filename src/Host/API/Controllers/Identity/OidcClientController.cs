using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// OIDC Client endpoints for SSO login.
/// Public endpoints — no authentication required.
/// Used by both Admin and User login pages to initiate and handle SSO login.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/oidc")]
[BelongsToModule("Identity")]
public class OidcClientController : ControllerBase
{
    private readonly IOidcClientService _oidcClientService;
    private readonly IIdentityProviderRepository _idpRepository;
    private readonly IExternalLoginRepository _externalLoginRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public OidcClientController(
        IOidcClientService oidcClientService,
        IIdentityProviderRepository idpRepository,
        IExternalLoginRepository externalLoginRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _oidcClientService = oidcClientService;
        _idpRepository = idpRepository;
        _externalLoginRepository = externalLoginRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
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
    public async Task<IActionResult> GetAdminProviders([FromQuery] Guid? tenantId = null)
    {
        var providers = await _idpRepository.GetEnabledForAdminsAsync(tenantId);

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
    public async Task<IActionResult> GetUserProviders([FromQuery] Guid? tenantId = null)
    {
        var providers = await _idpRepository.GetEnabledForUsersAsync(tenantId);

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
                // Auto-link: check if an Admin exists with this email
                var existingAdmin = await _adminRepository.GetByEmailAsync(userInfo.Email);
                if (existingAdmin != null)
                {
                    externalLogin = new Identity.Domain.Entities.ExternalLogin
                    {
                        AdminId = existingAdmin.Id,
                        ProviderName = userInfo.ProviderName,
                        ProviderKey = userInfo.Subject,
                    };
                    await _externalLoginRepository.AddAsync(externalLogin);
                    await _unitOfWork.SaveChangesAsync(HttpContext.RequestAborted);
                }
                else
                {
                    // Auto-link: check if a User exists with this email
                    var existingUser = await _userRepository.GetByEmailAsync(userInfo.Email);
                    if (existingUser != null)
                    {
                        externalLogin = new Identity.Domain.Entities.ExternalLogin
                        {
                            UserId = existingUser.Id,
                            ProviderName = userInfo.ProviderName,
                            ProviderKey = userInfo.Subject,
                        };
                        await _externalLoginRepository.AddAsync(externalLogin);
                        await _unitOfWork.SaveChangesAsync(HttpContext.RequestAborted);
                    }
                }

                // If still null, return explicit error to Prompt standard registration routing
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
            // The actual JWT generation is handled by the respective auth command handler
            // We just return the linked account info so the frontend can complete login
            if (externalLogin.AdminId.HasValue)
            {
                return Ok(
                    new
                    {
                        type = "admin",
                        adminId = externalLogin.AdminId.Value,
                        providerName = userInfo.ProviderName,
                        email = userInfo.Email,
                    }
                );
            }
            else if (externalLogin.UserId.HasValue)
            {
                return Ok(
                    new
                    {
                        type = "user",
                        userId = externalLogin.UserId.Value,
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
