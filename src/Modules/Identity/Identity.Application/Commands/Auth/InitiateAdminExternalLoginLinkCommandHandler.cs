using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="InitiateAdminExternalLoginLinkCommand"/>. Sudo elevation is enforced by
/// <c>SovereignAccountSecurityBehavior</c> before this handler runs.
/// </summary>
public sealed class InitiateAdminExternalLoginLinkCommandHandler
    : IRequestHandler<InitiateAdminExternalLoginLinkCommand, Result<InitiateExternalLinkResultDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityProviderRepository _idpRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOidcClientService _oidcClientService;
    private readonly ISamlClientService _samlClientService;
    private readonly ILocalizer _l;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;

    /// <summary>Initializes a new instance of <see cref="InitiateAdminExternalLoginLinkCommandHandler"/>.</summary>
    public InitiateAdminExternalLoginLinkCommandHandler(
        ICurrentUser currentUser,
        IIdentityProviderRepository idpRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IOidcClientService oidcClientService,
        ISamlClientService samlClientService,
        ILocalizer localizer,
        IOptions<CentralFederationOptions>? federationOptions = null
    )
    {
        _currentUser = currentUser;
        _idpRepository = idpRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _oidcClientService = oidcClientService;
        _samlClientService = samlClientService;
        _l = localizer;
        _federationOptions = federationOptions;
    }

    /// <inheritdoc />
    public async Task<Result<InitiateExternalLinkResultDto>> Handle(
        InitiateAdminExternalLoginLinkCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId || !_currentUser.IsAdmin)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var providerId = _idEncryption.TryDecrypt(request.IdentityProviderId);
        if (providerId is null || providerId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid identity provider id.");

        // The link is bound to the caller's HOME tenant (never an X-Tenant-Context drill-down).
        var homeTenantId = _currentUser.ClaimTenantId;

        var mode = "inherit";
        if (homeTenantId.HasValue)
        {
            var tenant = await _tenantRepository.GetByIdWithSettingsAsync(homeTenantId.Value, ct);
            if (tenant is null || tenant.IsDeleted || !tenant.IsActive || tenant.IsSuspended)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("identityProvider"));
            mode = tenant.Settings?.IdentityProviderMode ?? "inherit";
        }

        // Same visibility engine as /login and the Account Console list: the provider must be
        // active, admin-enabled and in scope (inherit/custom, tenant shadowing).
        var allowed = await _idpRepository.GetEnabledForAdminsAsync(homeTenantId, mode, ct);
        var provider = allowed.FirstOrDefault(p => p.Id == providerId.Value);
        if (provider is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("identityProvider"));

        var protocol = (provider.Protocol ?? string.Empty).Trim().ToLowerInvariant();

        if (protocol == "saml")
        {
            var hasContext =
                !string.IsNullOrWhiteSpace(request.ReturnOrigin)
                || !string.IsNullOrWhiteSpace(request.ReturnPath);
            var samlUrl = hasContext
                ? await _samlClientService.CreateLinkRequestUrlWithContextAsync(
                    provider.Id,
                    adminId,
                    homeTenantId,
                    request.RedirectUri,
                    new ExternalLoginInitiationContext(
                        ReturnOrigin: request.ReturnOrigin,
                        ReturnPath: request.ReturnPath
                    ),
                    ct
                )
                : await _samlClientService.CreateLinkRequestUrlAsync(
                    provider.Id,
                    adminId,
                    homeTenantId,
                    request.RedirectUri,
                    ct
                );
            if (samlUrl.IsFailure)
                return Result.Failure<InitiateExternalLinkResultDto>(samlUrl.Error);

            return new InitiateExternalLinkResultDto(samlUrl.Value, "saml");
        }

        if (protocol is not ("oidc" or "oauth2"))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Unsupported identity provider protocol '{provider.Protocol}'."
            );

        try
        {
            var useCentralCallback = _federationOptions?.Value.IsCentralOidcCallbackActive ?? false;
            var callbackUrl = useCentralCallback || string.IsNullOrWhiteSpace(request.RedirectUri)
                ? request.DefaultCallbackUrl
                : request.RedirectUri!;
            var linkOrigin =
                !string.IsNullOrWhiteSpace(request.ReturnOrigin)
                    ? request.ReturnOrigin
                    : !string.IsNullOrWhiteSpace(request.RedirectUri)
                        && Uri.TryCreate(request.RedirectUri, UriKind.Absolute, out var ru)
                        ? ru.GetLeftPart(UriPartial.Authority)
                        : null;

            var challenge =
                useCentralCallback
                || !string.IsNullOrWhiteSpace(request.ReturnOrigin)
                || !string.IsNullOrWhiteSpace(request.ReturnPath)
                    ? await _oidcClientService.CreateChallengeWithContextAsync(
                        provider.Id,
                        callbackUrl,
                        new ExternalLoginInitiationContext(
                            ReturnOrigin: linkOrigin,
                            ReturnPath: request.ReturnPath ?? "/account/security"
                        ),
                        ExternalAuthPurposes.Link,
                        adminId,
                        homeTenantId,
                        ct
                    )
                    : await _oidcClientService.CreateChallengeAsync(
                        provider.Id,
                        callbackUrl,
                        ExternalAuthPurposes.Link,
                        adminId,
                        homeTenantId,
                        ct
                    );

            return new InitiateExternalLinkResultDto(
                challenge.AuthorizationUrl,
                protocol,
                challenge.State
            );
        }
        catch (InvalidOperationException ex)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, ex.Message);
        }
    }
}
