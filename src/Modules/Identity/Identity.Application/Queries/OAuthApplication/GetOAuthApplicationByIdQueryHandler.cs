using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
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
