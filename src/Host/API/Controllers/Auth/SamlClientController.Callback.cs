using API.Extensions;
using global::Identity.Application.Commands.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Legacy single-use SAML callback exchange endpoint for <see cref="SamlClientController"/>.
/// </summary>
public sealed partial class SamlClientController
{
    /// <summary>
    /// Redeems the short-lived, single-use code minted by <see cref="AssertionConsumerService"/>.
    /// Returns the JWT access/refresh tokens in the response body only — never in a URL — mirroring the OIDC
    /// callback exchange in <c>OidcClientController.Callback</c>. When the account needs a SCRIPE second factor
    /// (<c>requires2FA = true</c>) the tokens are empty and <c>twoFactorPendingToken</c> must be redeemed through the
    /// existing 2FA verification endpoint.
    /// </summary>
    [HttpPost("callback")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Callback(
        [FromBody] SamlCallbackRequest request,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new CompleteSamlLoginCommand(request.Code, request.State),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        var authResult = result.Value;
        return this.ToIdempotentOkResult(
            result,
            new
            {
                type = authResult.Type,
                accessToken = authResult.AccessToken,
                refreshToken = authResult.RefreshToken,
                expiresAt = authResult.ExpiresAt,
                subscriptionStatus = authResult.SubscriptionStatus,
                gracePhase = authResult.GracePhase,
                editionName = authResult.EditionName,
                requires2FA = authResult.Requires2FA,
                twoFactorPendingToken = authResult.TwoFactorPendingToken,
                mustChangePassword = authResult.MustChangePassword,
                staySignedIn = authResult.StaySignedIn,
                requireMfaEnrollment = authResult.RequireMfaEnrollment,
            }
        );
    }
}
