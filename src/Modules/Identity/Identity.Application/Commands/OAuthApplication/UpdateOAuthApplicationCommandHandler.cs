using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using OpenIddict.Abstractions;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Handler for UpdateOAuthApplicationCommand.
/// Partially updates an OAuth application via OpenIddict Application Manager.
/// </summary>
public sealed partial class UpdateOAuthApplicationCommandHandler
    : IRequestHandler<UpdateOAuthApplicationCommand, Result>
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly bool _allowHttpRedirectUris;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateOAuthApplicationCommandHandler"/>.
    /// </summary>
    public UpdateOAuthApplicationCommandHandler(
        IOpenIddictApplicationManager applicationManager,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IOAuthApplicationRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IConfiguration? configuration = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _applicationManager = applicationManager;
        _idEncryption = idEncryption;
        _l = localizer;
        _repository = repository;
        _unitOfWork = unitOfWork;
        _allowHttpRedirectUris = OAuthApplicationValidationHelper.IsDevelopmentEnvironment(
            configuration
        );
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Partially updates an OpenIddict OAuth application and its synchronized tenant mirror record.
    /// </summary>
    public async Task<Result> Handle(UpdateOAuthApplicationCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));
        var id = idDecrypted.Value;

        // Tenant-ownership guard MUST run before touching OpenIddict's own store: OpenIddict's
        // application manager has no tenant column of its own (the tenant tag lives only inside
        // an opaque JSON Properties blob, invisible to BaseDbContext's tenant filter), so
        // FindByIdAsync/UpdateAsync below would otherwise mutate ANY tenant's live OAuth client
        // (redirect URIs, PKCE, consent) -- our own mirror table IS correctly tenant-filtered and
        // must gate the whole operation, not just its own sync step at the end.
        var customApp = await _repository.GetByIdAsync(id, ct);
        if (customApp == null)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

        if (
            request.RowVersion is { Length: > 0 }
            && customApp.RowVersion is { Length: > 0 }
            && !customApp.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The OAuth application record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        var uriError = OAuthApplicationValidationHelper.ValidateApplicationUris(
            request.SamlAcsUrl,
            request.RedirectUrisJson,
            request.PostLogoutRedirectUrisJson,
            request.LogoUri,
            _allowHttpRedirectUris
        );
        if (uriError is not null)
            return Result.Failure(uriError);

        if (
            !string.IsNullOrWhiteSpace(request.SamlSpEntityId)
            && await _repository.SamlSpEntityIdExistsAsync(request.SamlSpEntityId, id, ct)
        )
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "A SAML Service Provider with this Entity ID already exists."
            );
        }

        // OpenIddict's EF Core application store is classified as PlatformOnly. Elevate ONLY the
        // OpenIddict store lookup/update strictly AFTER tenant ownership on customApp is verified.
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "UpdateOAuthApplication.OpenIddictStore"
            )
        )
        {
            var application = await _applicationManager.FindByIdAsync(id.ToString(), ct);
            if (application == null)
                return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

            var descriptor = new OpenIddictApplicationDescriptor();
            await _applicationManager.PopulateAsync(descriptor, application, ct);

            ApplyDescriptorUpdates(descriptor, request, customApp);
            await _applicationManager.UpdateAsync(application, descriptor, ct);
        }

        // Sync with domain entity (already loaded and tenant-verified above)
        if (request.DisplayName != null)
            customApp.DisplayName = request.DisplayName;
        if (request.RedirectUrisJson != null)
            customApp.RedirectUrisJson = request.RedirectUrisJson;
        if (request.PostLogoutRedirectUrisJson != null)
            customApp.PostLogoutRedirectUrisJson = request.PostLogoutRedirectUrisJson;
        if (request.AllowedScopes != null)
            customApp.AllowedScopes = request.AllowedScopes;
        if (request.AllowedGrantTypes != null)
            customApp.AllowedGrantTypes = request.AllowedGrantTypes;
        if (request.Protocol != null)
            customApp.Protocol = request.Protocol;
        if (request.RequireConsent.HasValue)
            customApp.RequireConsent = request.RequireConsent.Value;
        if (request.RequirePkce.HasValue)
            customApp.RequirePkce = request.RequirePkce.Value;
        if (request.LogoUri != null)
            customApp.LogoUri = request.LogoUri;
        if (request.Description != null)
            customApp.Description = request.Description;
        if (request.AccessTokenLifetimeMinutes.HasValue)
            customApp.AccessTokenLifetimeMinutes = request.AccessTokenLifetimeMinutes.Value;
        if (request.RefreshTokenLifetimeDays.HasValue)
            customApp.RefreshTokenLifetimeDays = request.RefreshTokenLifetimeDays.Value;
        if (request.SamlSpEntityId != null)
            customApp.SamlSpEntityId = request.SamlSpEntityId;
        if (request.SamlAcsUrl != null)
            customApp.SamlAcsUrl = request.SamlAcsUrl;
        if (request.SamlSpCertificate != null)
            customApp.SamlSpCertificate = request.SamlSpCertificate;

        _repository.Update(customApp);
        customApp.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The OAuth application record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
