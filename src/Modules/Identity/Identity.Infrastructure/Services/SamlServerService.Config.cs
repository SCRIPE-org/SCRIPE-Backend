using System.Security.Cryptography.X509Certificates;
using Core.Application.Common;
using Identity.Domain.Entities;
using ITfoxtec.Identity.Saml2;
using ITfoxtec.Identity.Saml2.MvcCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Binding, configuration and SP-registration validation helpers for <see cref="SamlServerService"/>.
/// </summary>
public partial class SamlServerService
{
    private Result<string> ResolveIdpEntityId(HttpRequest request)
    {
        var configured = _configuration[IdpEntityIdConfigKey]?.Trim();
        if (!string.IsNullOrEmpty(configured))
            return Result.Success(configured);

        if (_environment.IsDevelopment() || _environment.IsEnvironment("Testing"))
            return Result.Success($"{request.Scheme}://{request.Host}{MetadataRoute}");

        return Result.Failure<string>(
            Error.Problem(
                "Auth.SamlIdpEntityIdMissing",
                "SAML IdP EntityId (Saml:IdpEntityId) must be configured outside Development/Testing."
            )
        );
    }

    private Result<string> ResolveIdpBaseUrl(HttpRequest request)
    {
        var spBase = _configuration["Saml:SpBaseUrl"]?.Trim().TrimEnd('/');
        if (!string.IsNullOrEmpty(spBase))
            return Result.Success(spBase);

        var entityId = _configuration[IdpEntityIdConfigKey]?.Trim();
        if (
            !string.IsNullOrEmpty(entityId)
            && Uri.TryCreate(entityId, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        )
        {
            return Result.Success(uri.GetLeftPart(UriPartial.Authority));
        }

        if (_environment.IsDevelopment() || _environment.IsEnvironment("Testing"))
            return Result.Success($"{request.Scheme}://{request.Host}");

        return Result.Failure<string>(
            Error.Problem(
                "Auth.SamlIdpBaseUrlMissing",
                "SAML IdP base URL (Saml:SpBaseUrl or HTTP(S) Saml:IdpEntityId) must be configured outside Development/Testing."
            )
        );
    }

    /// <summary>Reads the AuthnRequest with the binding that matches the HTTP method (GET = Redirect, POST = POST).</summary>
    private static async Task<Saml2Binding> ReadRequestAsync(
        HttpRequest request,
        Saml2AuthnRequest saml2AuthnRequest
    )
    {
        var generic = await request.ToGenericHttpRequestAsync();
        if (HttpMethods.IsPost(request.Method))
        {
            var postBinding = new Saml2PostBinding();
            postBinding.ReadSamlRequest(generic, saml2AuthnRequest);
            return postBinding;
        }

        var redirectBinding = new Saml2RedirectBinding();
        redirectBinding.ReadSamlRequest(generic, saml2AuthnRequest);
        return redirectBinding;
    }

    private static async Task UnbindAsync(
        HttpRequest request,
        Saml2Binding binding,
        Saml2AuthnRequest saml2AuthnRequest
    )
    {
        var generic = await request.ToGenericHttpRequestAsync();
        switch (binding)
        {
            case Saml2PostBinding post:
                post.Unbind(generic, saml2AuthnRequest);
                break;
            case Saml2RedirectBinding redirect:
                redirect.Unbind(generic, saml2AuthnRequest);
                break;
        }
    }

    private Result<Saml2Configuration> CreateSaml2Configuration(
        OAuthApplication application,
        HttpRequest request,
        bool enforceSpSignatureIfConfigured
    )
    {
        var idpEntityIdResult = ResolveIdpEntityId(request);
        if (idpEntityIdResult.IsFailure)
            return Result.Failure<Saml2Configuration>(idpEntityIdResult.Error);

        var config = new Saml2Configuration
        {
            Issuer = idpEntityIdResult.Value,
            AllowedIssuer = application.SamlSpEntityId,
            SingleSignOnDestination = new Uri(application.SamlAcsUrl!),
            SignatureValidationCertificates = new List<X509Certificate2>(),
            SignAuthnRequest = false,
            CertificateValidationMode = System
                .ServiceModel
                .Security
                .X509CertificateValidationMode
                .None,
            RevocationMode = X509RevocationMode.NoCheck,
        };

        // When the SP configured a public certificate, fail closed if it is malformed and enforce signature validation
        // on inbound AuthnRequests.
        if (!string.IsNullOrWhiteSpace(application.SamlSpCertificate))
        {
            if (
                !SamlCertificateHelper.TryLoadPublicCertificate(
                    application.SamlSpCertificate,
                    out var spCertificate
                )
            )
            {
                return Result.Failure<Saml2Configuration>(
                    Error.Validation(
                        "SAML_SP_CERTIFICATE_INVALID",
                        "The registered SP signing certificate is invalid."
                    )
                );
            }

            config.SignatureValidationCertificates.Add(spCertificate!);
            if (enforceSpSignatureIfConfigured)
                config.SignAuthnRequest = true;
        }

        return config;
    }

    private Error? ValidateApplication(OAuthApplication application)
    {
        if (!string.Equals(application.Protocol, "saml", StringComparison.OrdinalIgnoreCase))
            return Error.Validation("SAML_APP_NOT_SAML", "Application is not configured for SAML.");

        if (
            string.IsNullOrEmpty(application.SamlAcsUrl)
            || !Uri.TryCreate(application.SamlAcsUrl, UriKind.Absolute, out var acsUri)
            || (
                acsUri.Scheme != Uri.UriSchemeHttps
                && !(_environment.IsDevelopment() && acsUri.Scheme == Uri.UriSchemeHttp)
            )
            || !string.IsNullOrEmpty(acsUri.UserInfo)
        )
        {
            return Error.Validation(
                "SAML_ACS_URL_REQUIRED",
                "A valid HTTPS SAML ACS URL is required for SP configurations."
            );
        }

        if (string.IsNullOrEmpty(application.SamlSpEntityId))
            return Error.Validation("SAML_SP_ENTITY_ID_REQUIRED", "SAML SP Entity ID is required.");

        return null;
    }
}
