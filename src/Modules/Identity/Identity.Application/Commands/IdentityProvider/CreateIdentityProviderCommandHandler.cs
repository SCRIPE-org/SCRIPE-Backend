using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Handler for CreateIdentityProviderCommand.
/// Creates a new identity provider scoped to the current user's tenant.
/// </summary>
public sealed class CreateIdentityProviderCommandHandler
    : ICommandHandler<CreateIdentityProviderCommand, string>
{
    private readonly IIdentityProviderRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ITenantQuotaService _quotaService;

    public CreateIdentityProviderCommandHandler(
        IIdentityProviderRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ITenantQuotaService quotaService
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _quotaService = quotaService;
    }

    public async Task<Result<string>> Handle(
        CreateIdentityProviderCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;

        if (tenantId.HasValue)
        {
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
