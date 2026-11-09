using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.IdentityProvider;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Handler for GetIdentityProviderByIdQuery — single detail.
/// </summary>
public sealed class GetIdentityProviderByIdQueryHandler
    : IRequestHandler<GetIdentityProviderByIdQuery, Result<IdentityProviderResponse>>
{
    private readonly IIdentityProviderRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetIdentityProviderByIdQueryHandler(
        IIdentityProviderRepository repository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<IdentityProviderResponse>> Handle(
        GetIdentityProviderByIdQuery request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Failure<IdentityProviderResponse>(
                Error.NotFound("NotFound", _l.NotFound("identityProvider"))
            );
        var id = idDecrypted.Value;

        var provider = await _repository.GetByIdAsync(id, ct);
        if (provider == null)
            return Result.Failure<IdentityProviderResponse>(
                Error.NotFound("NotFound", _l.NotFound("identityProvider"))
            );

        var response = new IdentityProviderResponse(
            Id: _idEncryption.Encrypt(provider.Id),
            Name: provider.Name,
            Slug: provider.Slug,
            Protocol: provider.Protocol,
            TenantId: provider.TenantId.HasValue
                ? _idEncryption.Encrypt(provider.TenantId.Value)
                : null,
            Authority: provider.Authority,
            AuthorizationEndpoint: provider.AuthorizationEndpoint,
            TokenEndpoint: provider.TokenEndpoint,
            UserInformationEndpoint: provider.UserInformationEndpoint,
            ClientId: provider.ClientId,
            HasClientSecret: !string.IsNullOrEmpty(provider.ClientSecretEncrypted),
            Scopes: provider.Scopes,
            RedirectUri: provider.RedirectUri,
            SamlIdpEntityId: provider.SamlIdpEntityId,
            SamlSsoUrl: provider.SamlSsoUrl,
            SamlCertificate: provider.SamlCertificate,
            ClaimMappingJson: provider.ClaimMappingJson,
            EnabledForAdmins: provider.EnabledForAdmins,
            EnabledForUsers: provider.EnabledForUsers,
            IconUrl: provider.IconUrl,
            ButtonColor: provider.ButtonColor,
            ButtonLabel: provider.ButtonLabel,
            DisplayOrder: provider.DisplayOrder,
            IsActive: provider.IsActive,
            CreatedAt: provider.CreatedAt,
            ModifiedAt: provider.ModifiedAt
        );

        return response;
    }
}
