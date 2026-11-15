using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessOidcCallbackCommand"/>.
/// Integrates with atomic database tracking changes, ID parameter decryption checks, and localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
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

    /// <summary>
    /// Initializes a new instance of <see cref="ProcessOidcCallbackCommandHandler"/>.
    /// </summary>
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

    /// <summary>
    /// Handles an OIDC callback by resolving or linking an external account and issuing tokens or workspace choices.
    /// </summary>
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
            var activeAdmins = await ResolveActiveAdminsAsync(userInfo, ct);

            ExternalLogin? externalLogin = null;

            if (activeAdmins.Count > 0)
            {
                // Ensure ExternalLogin exists for ALL matching active admin accounts
                await EnsureAdminExternalLoginsAsync(activeAdmins, userInfo, ct);

                // If multiple workspaces found → return workspace picker
                if (activeAdmins.Count > 1)
                {
                    return await CreateWorkspaceSelectionResultAsync(activeAdmins, userInfo, request.ProviderId, ct);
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
                externalLogin = await FindOrAutoLinkUserAsync(userInfo, ct);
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
                return await IssueAdminTokensAsync(
                    externalLogin.AdminId.Value,
                    userInfo,
                    request.IpAddress,
                    ct
                );
            }

            if (externalLogin.UserId.HasValue)
            {
                return await IssueUserTokensAsync(
                    externalLogin.UserId.Value,
                    userInfo,
                    request.IpAddress,
                    ct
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
