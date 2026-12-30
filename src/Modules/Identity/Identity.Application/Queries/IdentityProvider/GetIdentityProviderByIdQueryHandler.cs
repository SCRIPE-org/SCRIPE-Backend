using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.IdentityProvider;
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
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="GetIdentityProviderByIdQueryHandler"/>.
    /// </summary>
    /// <param name="repository">Repository for querying OAuth/SAML application entities.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    /// <param name="currentUser">Current principal used to resolve and enforce the tenant scope.</param>
    public GetIdentityProviderByIdQueryHandler(
        IIdentityProviderRepository repository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _l = localizer;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles <see cref="GetIdentityProviderByIdQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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

        var (scopeAllowed, scopeTenantId) = IdentityProviderScope.Resolve(
            _currentUser,
            request.TargetTenantId
        );
        if (!scopeAllowed)
            return Result.Failure<IdentityProviderResponse>(
                Error.Forbidden(ErrorCodes.Forbidden, "Platform operator scope is required.")
            );

        var provider = await _repository.GetByIdAsync(id, ct);
        if (provider == null || !IdentityProviderScope.OwnsProvider(provider, scopeTenantId))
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
            EnabledForOperationalUsers: provider.EnabledForOperationalUsers,
            EnabledForCustomerAccounts: provider.EnabledForCustomerAccounts,
            IconUrl: provider.IconUrl,
            ButtonColor: provider.ButtonColor,
            ButtonLabel: provider.ButtonLabel,
            DisplayOrder: provider.DisplayOrder,
            IsActive: provider.IsActive,
            CreatedAt: provider.CreatedAt,
            ModifiedAt: provider.ModifiedAt,
            TrustIdpMfa: provider.TrustIdpMfa,
            RowVersion: provider.RowVersion
        );

        return response;
    }
}
