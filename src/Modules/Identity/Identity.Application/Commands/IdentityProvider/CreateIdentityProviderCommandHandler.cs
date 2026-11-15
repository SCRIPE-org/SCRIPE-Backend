using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Handler for CreateIdentityProviderCommand.
/// Creates a new identity provider scoped to the current user's tenant.
/// </summary>
public sealed class CreateIdentityProviderCommandHandler
    : IRequestHandler<CreateIdentityProviderCommand, Result<string>>
{
    private readonly IIdentityProviderRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ITenantQuotaService _quotaService;
    private readonly IFeatureChecker _featureChecker;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateIdentityProviderCommandHandler"/> class.
    /// </summary>
    public CreateIdentityProviderCommandHandler(
        IIdentityProviderRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ITenantQuotaService quotaService,
        IFeatureChecker featureChecker
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _quotaService = quotaService;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Handles the create identity provider operation.
    /// </summary>
    public async Task<Result<string>> Handle(
        CreateIdentityProviderCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;

        if (tenantId.HasValue)
        {
            // SF-7: identity_providers.create is RequiredFeature-gated at role-grant time
            // (see IdentityPermissionProvider), but that only controls which roles get the
            // permission auto-synced to them when the tenant's edition changes — it is never
            // re-checked per request. A role that already holds the permission (a custom
            // role, or one that hasn't been re-synced since a downgrade) could still create
            // SSO providers after the tenant's plan no longer includes them. Enforce the same
            // flag here, mirroring AddTenantDomainCommandHandler's feature gate.
            var isSsoEnabled = await _featureChecker.IsEnabledAsync(
                tenantId.Value,
                "Identity.IdentityProviders.Enabled",
                ct
            );
            if (!isSsoEnabled)
            {
                return Result.Failure<string>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["identityProvider.ssoNotEnabled"])
                );
            }

            var quotaCheck = await _quotaService.CanCreateIdentityProviderAsync(tenantId.Value, ct);
            if (quotaCheck.IsFailure)
            {
                return Result.Failure<string>(quotaCheck.Error);
            }
        }

        // Check slug uniqueness within tenant
        if (await _repository.SlugExistsAsync(request.Slug, tenantId, ct: ct))
        {
            return Result.Failure<string>(
                Error.Conflict("SlugExists", _l["identityProvider.slugAlreadyExists"])
            );
        }

        var provider = new Identity.Domain.Entities.IdentityProvider
        {
            Name = request.Name,
            Slug = request.Slug,
            Protocol = request.Protocol ?? "oidc",
            TenantId = tenantId,
            Authority = request.Authority,
            AuthorizationEndpoint = request.AuthorizationEndpoint,
            TokenEndpoint = request.TokenEndpoint,
            UserInformationEndpoint = request.UserInformationEndpoint,
            ClientId = request.ClientId,
            ClientSecretEncrypted = _idEncryption.EncryptString(
                request.ClientSecret ?? string.Empty
            ),
            Scopes = request.Scopes ?? "openid profile email",
            RedirectUri = request.RedirectUri,
            SamlIdpEntityId = request.SamlIdpEntityId,
            SamlSsoUrl = request.SamlSsoUrl,
            SamlCertificate = request.SamlCertificate,
            ClaimMappingJson = request.ClaimMappingJson,
            EnabledForAdmins = request.EnabledForAdmins,
            EnabledForUsers = request.EnabledForUsers,
            IconUrl = request.IconUrl,
            ButtonColor = request.ButtonColor,
            ButtonLabel = request.ButtonLabel,
            DisplayOrder = request.DisplayOrder,
        };

        await _repository.AddAsync(provider, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(provider.Id);
    }
}
