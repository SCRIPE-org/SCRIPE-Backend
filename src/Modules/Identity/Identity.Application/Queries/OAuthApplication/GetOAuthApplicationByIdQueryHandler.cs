using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.OAuthApplication;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Handler for GetOAuthApplicationByIdQuery — single detail.
/// </summary>
public sealed class GetOAuthApplicationByIdQueryHandler
    : IRequestHandler<GetOAuthApplicationByIdQuery, Result<OAuthApplicationResponse>>
{
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOAuthApplicationByIdQueryHandler"/>.
    /// </summary>
    /// <param name="repository">Repository for querying OAuth/SAML application entities.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetOAuthApplicationByIdQueryHandler(
        IOAuthApplicationRepository repository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetOAuthApplicationByIdQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<OAuthApplicationResponse>> Handle(
        GetOAuthApplicationByIdQuery request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Failure<OAuthApplicationResponse>(
                Error.NotFound("NotFound", _l.NotFound("oauthApplication"))
            );
        var id = idDecrypted.Value;

        var app = await _repository.GetByIdAsync(id, ct);
        if (app == null)
            return Result.Failure<OAuthApplicationResponse>(
                Error.NotFound("NotFound", _l.NotFound("oauthApplication"))
            );

        var response = new OAuthApplicationResponse(
            Id: _idEncryption.Encrypt(app.Id),
            DisplayName: app.DisplayName,
            Protocol: app.Protocol,
            SamlSpEntityId: app.SamlSpEntityId,
            SamlAcsUrl: app.SamlAcsUrl,
            SamlSpCertificate: app.SamlSpCertificate,
            ClientId: app.ClientId,
            HasClientSecret: !string.IsNullOrEmpty(app.ClientSecretHash),
            ClientType: app.ClientType,
            RedirectUrisJson: app.RedirectUrisJson,
            PostLogoutRedirectUrisJson: app.PostLogoutRedirectUrisJson,
            AllowedScopes: app.AllowedScopes,
            AllowedGrantTypes: app.AllowedGrantTypes,
            TenantId: app.TenantId.HasValue ? _idEncryption.Encrypt(app.TenantId.Value) : null,
            RequireConsent: app.RequireConsent,
            RequirePkce: app.RequirePkce,
            LogoUri: app.LogoUri,
            Description: app.Description,
            AccessTokenLifetimeMinutes: app.AccessTokenLifetimeMinutes,
            RefreshTokenLifetimeDays: app.RefreshTokenLifetimeDays,
            IsActive: app.IsActive,
            CreatedAt: app.CreatedAt,
            ModifiedAt: app.ModifiedAt
        );

        return response;
    }
}
