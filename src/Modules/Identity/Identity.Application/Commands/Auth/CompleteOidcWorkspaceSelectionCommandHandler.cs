using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Completes an SSO login for the workspace the user picked. The single-use ticket created by
/// <see cref="ProcessOidcCallbackCommandHandler"/> or <see cref="AuthenticateExternalSamlUserCommandHandler"/>
/// binds the exact admin set, provider, subject and MFA facts; the selected tenant can only be one of
/// those admins, and the shared <see cref="IExternalAdminSessionService"/> applies lockout / suspension / hybrid MFA.
/// </summary>
public sealed partial class CompleteOidcWorkspaceSelectionCommandHandler
    : IRequestHandler<CompleteOidcWorkspaceSelectionCommand, Result<OidcAuthResult>>
{
    private readonly ICacheService _cache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminRepository _adminRepository;
    private readonly IExternalLoginRepository _externalLoginRepository;
    private readonly IExternalAdminSessionService _adminSessionService;
    private readonly ILocalizer _l;
    private readonly ITenantDomainRepository? _tenantDomainRepository;
    private readonly IIdentityUnitOfWork? _unitOfWork;
    private readonly IExternalAuthHandoffStore? _handoffStore;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;
    private readonly IExternalRedirectUriValidator? _redirectUriValidator;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IIdentityProviderRepository? _idpRepository;
    private readonly ITwoFactorPendingTicketService? _twoFactorTickets;
    private readonly IOptions<TenancySettings>? _tenancySettings;

    /// <summary>
    /// Initializes a new instance of <see cref="CompleteOidcWorkspaceSelectionCommandHandler"/>.
    /// </summary>
    public CompleteOidcWorkspaceSelectionCommandHandler(
        ICacheService cache,
        IIdEncryptionService idEncryption,
        IAdminRepository adminRepository,
        IExternalLoginRepository externalLoginRepository,
        IExternalAdminSessionService adminSessionService,
        ILocalizer localizer,
        ITenantDomainRepository? tenantDomainRepository = null,
        IIdentityUnitOfWork? unitOfWork = null,
        IExternalAuthHandoffStore? handoffStore = null,
        IOptions<CentralFederationOptions>? federationOptions = null,
        IExternalRedirectUriValidator? redirectUriValidator = null,
        ITenantRepository? tenantRepository = null,
        IIdentityProviderRepository? idpRepository = null,
        ITwoFactorPendingTicketService? twoFactorTickets = null,
        IOptions<TenancySettings>? tenancySettings = null
    )
    {
        _cache = cache;
        _idEncryption = idEncryption;
        _adminRepository = adminRepository;
        _externalLoginRepository = externalLoginRepository;
        _adminSessionService = adminSessionService;
        _l = localizer;
        _tenantDomainRepository = tenantDomainRepository;
        _unitOfWork = unitOfWork;
        _handoffStore = handoffStore;
        _federationOptions = federationOptions;
        _redirectUriValidator = redirectUriValidator;
        _tenantRepository = tenantRepository;
        _idpRepository = idpRepository;
        _twoFactorTickets = twoFactorTickets;
        _tenancySettings = tenancySettings;
    }

    /// <summary>
    /// Completes external SSO authentication for the selected administrator workspace.
    /// </summary>
    public async Task<Result<OidcAuthResult>> Handle(
        CompleteOidcWorkspaceSelectionCommand request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["auth.sessionExpired"])
            );
        }

        var tokenHash = ExternalAuthTokenHash.Hash(request.Token.Trim());
        var cacheKey = $"auth:ext-ws-select:{tokenHash}";
        var usedKey = $"auth:ext-ws-select-used:{tokenHash}";
        var loginData = await _cache.GetAsync<SsoTempLoginData>(cacheKey, ct);
        if (
            loginData is null
            || loginData.IdentityProviderId == Guid.Empty
            || loginData.AdminIds.Count == 0
        )
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["auth.sessionExpired"])
            );
        }

        Guid? targetTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            targetTenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (targetTenantId is null || targetTenantId == Guid.Empty)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(
                        ErrorCodes.InvalidId,
                        _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                    )
                );
            }
        }

        var offered = await _adminRepository.GetByIdsWithTenantAsync(loginData.AdminIds, ct);
        var chosen = offered.FirstOrDefault(a =>
            a.IsActive
            && a.IsAccountActivated
            && !a.IsDeleted
            && a.TenantId == targetTenantId
            && (
                a.Tenant is null
                || (a.Tenant.IsActive && !a.Tenant.IsSuspended && !a.Tenant.IsDeleted)
            )
        );
        if (chosen is null)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["auth.accountDeactivated"])
            );
        }

        Guid? providerTenantId = null;
        if (_idpRepository is not null)
        {
            var provider = await _idpRepository.GetByIdAsync(loginData.IdentityProviderId, ct);
            if (provider is null || !provider.IsActive)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["auth.accountDeactivated"])
                );
            }

            providerTenantId = provider.TenantId;
        }

        if (
            !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                providerTenantId,
                chosen.TenantId,
                chosen.Tenant,
                _tenantRepository,
                ct,
                loginData.ProviderName,
                _idpRepository
            )
        )
        {
            return Result.Failure<OidcAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        var link = await _externalLoginRepository.GetByAdminAndIdentityProviderAsync(
            chosen.Id,
            loginData.IdentityProviderId,
            loginData.ProviderName,
            ct
        );
        if (link is not null)
        {
            if (!string.Equals(link.ProviderKey, loginData.ProviderKey, StringComparison.Ordinal))
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["sso.subjectMismatch"])
                );
            }
        }
        else if (!await CanAutoLinkSelectedWorkspaceAsync(chosen, loginData, ct))
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["sso.subjectMismatch"])
            );
        }

        var validatedOrigin = await ResolveValidatedReturnOriginForChosenAsync(
            chosen,
            loginData,
            ct
        );
        if (validatedOrigin.IsFailure)
            return Result.Failure<OidcAuthResult>(validatedOrigin.Error);

        // Single use: exactly one concurrent redemption wins, replays fail.
        var claimed = await _cache.TryAddAsync(
            usedKey,
            new RedeemedMarker(),
            TimeSpan.FromMinutes(15),
            ct
        );
        await _cache.RemoveAsync(cacheKey, ct);
        if (!claimed)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["auth.sessionExpired"])
            );
        }

        if (link is not null)
        {
            await _externalLoginRepository.MarkUsedAsync(
                link.Id,
                loginData.IdentityProviderId,
                DateTime.UtcNow,
                ct
            );
        }
        else
        {
            await _externalLoginRepository.AddAsync(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    IdentityProviderId = loginData.IdentityProviderId,
                    ProviderName = loginData.ProviderName,
                    ProviderKey = loginData.ProviderKey,
                    Email = loginData.Email,
                    AdminId = chosen.Id,
                    LinkedAt = DateTime.UtcNow,
                    LastUsedAt = DateTime.UtcNow,
                },
                ct
            );
            if (_unitOfWork is not null)
                await _unitOfWork.SaveChangesAsync(ct);
        }

        var protocol = string.IsNullOrWhiteSpace(loginData.Protocol) ? "oidc" : loginData.Protocol;
        var source = string.Equals(protocol, "saml", StringComparison.OrdinalIgnoreCase)
            ? "saml"
            : "oidc";

        var outcome = await _adminSessionService.CompleteLoginAsync(
            chosen.Id,
            source: source,
            trustIdpMfa: loginData.TrustIdpMfa,
            mfaSatisfied: loginData.MfaSatisfied,
            staySignedIn: loginData.StaySignedIn,
            request.IpAddress,
            ct
        );
        if (!outcome.IsSuccess)
            return Result.Failure<OidcAuthResult>(outcome.Error);

        var baseResult = OidcAuthResult.FromExternalLogin(
            outcome.Value,
            loginData.ProviderName,
            loginData.Email
        );
        return await FinalizeWorkspaceSelectionResultAsync(
            chosen,
            loginData,
            baseResult,
            protocol,
            validatedOrigin.Value,
            ct
        );
    }
}
