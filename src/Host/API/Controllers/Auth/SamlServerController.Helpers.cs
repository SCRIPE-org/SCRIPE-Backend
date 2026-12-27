using API.Extensions;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.GetOidcIdentity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

namespace API.Controllers;

/// <summary>
/// Redirect, POST-binding resume, and refresh-cookie binding helpers for <see cref="SamlServerController"/>.
/// </summary>
public sealed partial class SamlServerController
{
    /// <summary>
    /// Bounces an anonymous browser through <c>/oidc/login</c> (which establishes the <c>OidcSession</c> cookie from the SPA
    /// session or sends the user to the SPA login) and back to this endpoint. A POST-binding payload cannot survive a redirect,
    /// so it is stashed server-side under a single-use handle.
    /// </summary>
    private async Task<IActionResult> RedirectToLoginAsync(
        HttpRequest samlRequest,
        string issuer,
        CancellationToken ct
    )
    {
        string returnPath;
        if (HttpMethods.IsPost(samlRequest.Method))
        {
            var form = await samlRequest.ReadFormAsync(ct);
            var samlRequestValue = form["SAMLRequest"].ToString();
            if (string.IsNullOrEmpty(samlRequestValue))
                return this.BadRequestError("Invalid SAML Request: Missing SAMLRequest");

            var handle = Identity.Application.Abstractions.ExternalAuthTokenHash.NewToken();
            var hash = Identity.Application.Abstractions.ExternalAuthTokenHash.Hash(handle);
            await _cache.SetAsync(
                ResumeKeyPrefix + hash,
                new SamlPendingSsoRequest
                {
                    SamlRequest = samlRequestValue,
                    RelayState = form["RelayState"].ToString(),
                    Issuer = issuer,
                },
                ResumeLifetime,
                ct
            );
            returnPath = $"{Request.PathBase}{Request.Path}?resume={handle}";
        }
        else
        {
            // Redirect binding: the raw query string (incl. Signature / SigAlg) is replayed untouched.
            returnPath = $"{Request.PathBase}{Request.Path}{Request.QueryString}";
        }

        return Redirect($"/oidc/login?returnUrl={Uri.EscapeDataString(returnPath)}");
    }

    private HttpRequest BuildSyntheticPostRequest(SamlPendingSsoRequest pending)
    {
        var syntheticContext = new DefaultHttpContext();
        syntheticContext.Request.Method = HttpMethods.Post;
        syntheticContext.Request.Scheme = Request.Scheme;
        syntheticContext.Request.Host = Request.Host;
        syntheticContext.Request.PathBase = Request.PathBase;
        syntheticContext.Request.Path = Request.Path;
        syntheticContext.Request.ContentType = "application/x-www-form-urlencoded";

        var fields = new Dictionary<string, StringValues> { ["SAMLRequest"] = pending.SamlRequest };
        if (!string.IsNullOrEmpty(pending.RelayState))
            fields["RelayState"] = pending.RelayState;

        syntheticContext.Request.Form = new FormCollection(fields);
        return syntheticContext.Request;
    }

    private async Task<bool> IsOidcSessionActiveAsync(
        Guid sessionUserId,
        bool sessionIsOperationalUser,
        CancellationToken ct
    )
    {
        if (
            !Request.Cookies.TryGetValue(_refreshCookieName, out var refreshTokenValue)
            || string.IsNullOrEmpty(refreshTokenValue)
        )
        {
            return false;
        }

        var identityCheck = await _mediator.Send(new GetOidcIdentityQuery(refreshTokenValue), ct);
        return identityCheck.IsSuccess
            && identityCheck.Value is not null
            && identityCheck.Value.Id == sessionUserId
            && identityCheck.Value.IsOperationalUser == sessionIsOperationalUser;
    }
}
