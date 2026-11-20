using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Configuration;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Shared scheme and URI-array validation helpers for OAuth/SAML client application registration and updates.
/// </summary>
internal static class OAuthApplicationValidationHelper
{
    internal static bool IsDevelopmentEnvironment(IConfiguration? configuration)
    {
        var env =
            configuration?["ASPNETCORE_ENVIRONMENT"]
            ?? configuration?["DOTNET_ENVIRONMENT"]
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        return string.Equals(env, "Development", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsAllowedWebSchemeUri(string? value, bool allowHttp)
    {
        if (
            string.IsNullOrWhiteSpace(value)
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo)
        )
        {
            return false;
        }

        return uri.Scheme == Uri.UriSchemeHttps || (allowHttp && uri.Scheme == Uri.UriSchemeHttp);
    }

    internal static bool AreValidUriArrayJson(string? json, bool allowHttp)
    {
        if (string.IsNullOrWhiteSpace(json))
            return true;

        try
        {
            var uris = JsonSerializer.Deserialize<string[]>(json);
            return uris is not null && uris.All(u => IsAllowedWebSchemeUri(u, allowHttp));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    internal static Error? ValidateApplicationUris(
        string? samlAcsUrl,
        string? redirectUrisJson,
        string? postLogoutRedirectUrisJson,
        string? logoUri,
        bool allowHttp
    )
    {
        if (!string.IsNullOrWhiteSpace(samlAcsUrl) && !IsAllowedWebSchemeUri(samlAcsUrl, allowHttp))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                allowHttp
                    ? "SamlAcsUrl must be a valid http or https URL."
                    : "SamlAcsUrl must be a valid HTTPS URL."
            );
        }

        if (!string.IsNullOrWhiteSpace(logoUri) && !IsAllowedWebSchemeUri(logoUri, allowHttp))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                allowHttp
                    ? "LogoUri must be a valid http or https URL."
                    : "LogoUri must be a valid HTTPS URL."
            );
        }

        if (!AreValidUriArrayJson(redirectUrisJson, allowHttp))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                allowHttp
                    ? "All redirect URIs must be valid http or https URLs."
                    : "All redirect URIs must be valid HTTPS URLs."
            );
        }

        if (!AreValidUriArrayJson(postLogoutRedirectUrisJson, allowHttp))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                allowHttp
                    ? "All post-logout redirect URIs must be valid http or https URLs."
                    : "All post-logout redirect URIs must be valid HTTPS URLs."
            );
        }

        return null;
    }
}
