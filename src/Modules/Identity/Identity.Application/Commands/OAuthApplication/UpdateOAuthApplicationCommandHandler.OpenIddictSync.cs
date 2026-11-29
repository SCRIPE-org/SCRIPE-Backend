using System.Text.Json;
using OpenIddict.Abstractions;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// OpenIddict descriptor mapping half of <see cref="UpdateOAuthApplicationCommandHandler"/>.
/// </summary>
public sealed partial class UpdateOAuthApplicationCommandHandler
{
    private static void ApplyDescriptorUpdates(
        OpenIddictApplicationDescriptor descriptor,
        UpdateOAuthApplicationCommand request,
        Identity.Domain.Entities.OAuthApplication customApp
    )
    {
        if (request.DisplayName != null)
            descriptor.DisplayName = request.DisplayName;

        if (request.AllowedGrantTypes != null || request.AllowedScopes != null)
        {
            descriptor.Permissions.Clear();
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Authorization);
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Token);
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.EndSession);
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Revocation);
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Introspection);

            // customApp is the tenant-verified entity already loaded earlier in this method,
            // so we read its real current grant types instead of guessing.
            var grantTypesStr =
                request.AllowedGrantTypes
                ?? (
                    !string.IsNullOrWhiteSpace(customApp.AllowedGrantTypes)
                        ? customApp.AllowedGrantTypes
                        : "authorization_code"
                );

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

            var scopesStr = request.AllowedScopes ?? "openid profile email roles";
            foreach (var scope in scopesStr.Split(' ', StringSplitOptions.RemoveEmptyEntries))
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

        if (request.Protocol != null)
            descriptor.Properties["Protocol"] = JsonSerializer.SerializeToElement(request.Protocol);
        if (request.SamlSpEntityId != null)
            descriptor.Properties["SamlSpEntityId"] = JsonSerializer.SerializeToElement(
                request.SamlSpEntityId
            );
        if (request.SamlAcsUrl != null)
            descriptor.Properties["SamlAcsUrl"] = JsonSerializer.SerializeToElement(
                request.SamlAcsUrl
            );
        if (request.SamlSpCertificate != null)
            descriptor.Properties["SamlSpCertificate"] = JsonSerializer.SerializeToElement(
                request.SamlSpCertificate
            );
        if (request.RequireConsent.HasValue)
            descriptor.Properties["RequireConsent"] = JsonSerializer.SerializeToElement(
                request.RequireConsent.Value.ToString()
            );
        if (request.RequirePkce.HasValue)
            descriptor.Properties["RequirePkce"] = JsonSerializer.SerializeToElement(
                request.RequirePkce.Value.ToString()
            );
        if (request.LogoUri != null)
            descriptor.Properties["LogoUri"] = JsonSerializer.SerializeToElement(request.LogoUri);
        if (request.Description != null)
            descriptor.Properties["Description"] = JsonSerializer.SerializeToElement(
                request.Description
            );
        if (request.AccessTokenLifetimeMinutes.HasValue)
            descriptor.Properties["AccessTokenLifetimeMinutes"] = JsonSerializer.SerializeToElement(
                request.AccessTokenLifetimeMinutes.Value.ToString()
            );
        if (request.RefreshTokenLifetimeDays.HasValue)
            descriptor.Properties["RefreshTokenLifetimeDays"] = JsonSerializer.SerializeToElement(
                request.RefreshTokenLifetimeDays.Value.ToString()
            );
    }
}
