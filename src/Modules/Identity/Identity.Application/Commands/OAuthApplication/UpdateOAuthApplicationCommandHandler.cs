using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using OpenIddict.Abstractions;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Handler for UpdateOAuthApplicationCommand.
/// Partially updates an OAuth application via OpenIddict Application Manager.
/// </summary>
public sealed class UpdateOAuthApplicationCommandHandler
    : IRequestHandler<UpdateOAuthApplicationCommand, Result>
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateOAuthApplicationCommandHandler"/>.
    /// </summary>
    public UpdateOAuthApplicationCommandHandler(
        IOpenIddictApplicationManager applicationManager,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IOAuthApplicationRepository repository,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _applicationManager = applicationManager;
        _idEncryption = idEncryption;
        _l = localizer;
        _repository = repository;
        _unitOfWork = unitOfWork;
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
                string.IsNullOrWhiteSpace(conflictMsg) || conflictMsg == "entity.concurrencyConflict"
                    ? "The OAuth application record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Find the application in OpenIddict
        var application = await _applicationManager.FindByIdAsync(id.ToString(), ct);
        if (application == null)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("oauthApplication")));

        // Get the existing descriptor
        var descriptor = new OpenIddictApplicationDescriptor();
        await _applicationManager.PopulateAsync(descriptor, application, ct);

        // Update basic fields
        if (request.DisplayName != null)
            descriptor.DisplayName = request.DisplayName;

        // Permissions Update
        if (request.AllowedGrantTypes != null || request.AllowedScopes != null)
        {
            descriptor.Permissions.Clear();
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Authorization);
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Token);
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.EndSession);
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Revocation);
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Introspection);

            // Re-apply grant types
            // Retrieve current string or new one
            string grantTypesStr;
            if (request.AllowedGrantTypes != null)
            {
                grantTypesStr = request.AllowedGrantTypes;
            }
            else
            {
                // customApp is the tenant-verified entity already loaded earlier in this method,
                // so we read its real current grant types instead of guessing. This preserves
                // whatever grant types were previously configured (e.g. client_credentials plus
                // refresh_token) when the caller is only touching AllowedScopes -- otherwise those
                // other grant types would be silently stripped from the live OpenIddict application.
                grantTypesStr = !string.IsNullOrWhiteSpace(customApp.AllowedGrantTypes)
                    ? customApp.AllowedGrantTypes
                    : "authorization_code"; // Fallback only if the entity itself has nothing set
            }

            var grantTypes = grantTypesStr.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var gt in grantTypes)
            {
                if (gt == "authorization_code")
                {
                    descriptor.Permissions.Add(
                        OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode
                    );
                    descriptor.Permissions.Add(OpenIddictConstants.Permissions.ResponseTypes.Code);
                }
                else if (gt == "client_credentials")
                {
                    descriptor.Permissions.Add(
                        OpenIddictConstants.Permissions.GrantTypes.ClientCredentials
                    );
                }
                else if (gt == "password")
                {
                    descriptor.Permissions.Add(OpenIddictConstants.Permissions.GrantTypes.Password);
                }
                else if (gt == "refresh_token")
                {
                    descriptor.Permissions.Add(
                        OpenIddictConstants.Permissions.GrantTypes.RefreshToken
                    );
                }
            }

            // Re-apply scopes
            string scopesStr = request.AllowedScopes ?? "openid profile email roles";
            var scopes = scopesStr.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var scope in scopes)
            {
                descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + scope);
            }
        }

        if (request.RedirectUrisJson != null)
        {
            descriptor.RedirectUris.Clear();
            var uris = JsonSerializer.Deserialize<string[]>(request.RedirectUrisJson);
            if (uris != null)
            {
                foreach (var uri in uris)
                    descriptor.RedirectUris.Add(new Uri(uri));
            }
        }

        if (request.PostLogoutRedirectUrisJson != null)
        {
            descriptor.PostLogoutRedirectUris.Clear();
            var uris = JsonSerializer.Deserialize<string[]>(request.PostLogoutRedirectUrisJson);
            if (uris != null)
            {
                foreach (var uri in uris)
                    descriptor.PostLogoutRedirectUris.Add(new Uri(uri));
            }
        }

        // Expanded properties updating
        if (request.Protocol != null)
            descriptor.Properties["Protocol"] = System.Text.Json.JsonSerializer.SerializeToElement(
                request.Protocol
            );
        if (request.SamlSpEntityId != null)
            descriptor.Properties["SamlSpEntityId"] =
                System.Text.Json.JsonSerializer.SerializeToElement(request.SamlSpEntityId);
        if (request.SamlAcsUrl != null)
            descriptor.Properties["SamlAcsUrl"] =
                System.Text.Json.JsonSerializer.SerializeToElement(request.SamlAcsUrl);
        if (request.SamlSpCertificate != null)
            descriptor.Properties["SamlSpCertificate"] =
                System.Text.Json.JsonSerializer.SerializeToElement(request.SamlSpCertificate);
        if (request.RequireConsent.HasValue)
            descriptor.Properties["RequireConsent"] =
                System.Text.Json.JsonSerializer.SerializeToElement(
                    request.RequireConsent.Value.ToString()
                );
        if (request.RequirePkce.HasValue)
            descriptor.Properties["RequirePkce"] =
                System.Text.Json.JsonSerializer.SerializeToElement(
                    request.RequirePkce.Value.ToString()
                );
        if (request.LogoUri != null)
            descriptor.Properties["LogoUri"] = System.Text.Json.JsonSerializer.SerializeToElement(
                request.LogoUri
            );
        if (request.Description != null)
            descriptor.Properties["Description"] =
                System.Text.Json.JsonSerializer.SerializeToElement(request.Description);
        if (request.AccessTokenLifetimeMinutes.HasValue)
            descriptor.Properties["AccessTokenLifetimeMinutes"] =
                System.Text.Json.JsonSerializer.SerializeToElement(
                    request.AccessTokenLifetimeMinutes.Value.ToString()
                );
        if (request.RefreshTokenLifetimeDays.HasValue)
            descriptor.Properties["RefreshTokenLifetimeDays"] =
                System.Text.Json.JsonSerializer.SerializeToElement(
                    request.RefreshTokenLifetimeDays.Value.ToString()
                );

        // Let OpenIddict update the application
        await _applicationManager.UpdateAsync(application, descriptor, ct);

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
                string.IsNullOrWhiteSpace(conflictMsg) || conflictMsg == "entity.concurrencyConflict"
                    ? "The OAuth application record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
