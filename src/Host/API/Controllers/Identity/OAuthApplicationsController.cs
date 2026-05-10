using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.OAuthApplication;
using global::Identity.Application.DTOs.OAuthApplication;
using global::Identity.Application.Queries.OAuthApplication;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// OAuth Application management — CRUD for third-party apps registered to
/// authenticate against NEXORA (OIDC Server mode).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/oauth-applications")]
[AdminOnly]
[BelongsToModule("Identity")]
public class OAuthApplicationsController : ControllerBase
{
    private readonly ISender _mediator;

    public OAuthApplicationsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of registered OAuth applications
    /// </summary>
    [HttpGet]
    [PermissionRequired("oauth_apps.view")]
    [ProducesResponseType(
        typeof(PagedResult<OAuthApplicationListResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetOAuthApplicationsQuery(page, pageSize, search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get OAuth application by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("oauth_apps.view")]
    [ProducesResponseType(typeof(OAuthApplicationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetOAuthApplicationByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Register a new OAuth application.
    /// Returns the generated client_id and client_secret (secret shown only once).
    /// </summary>
    [HttpPost]
    [PermissionRequired("oauth_apps.create")]
    [ProducesResponseType(typeof(CreateOAuthApplicationResult), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateOAuthApplicationRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateOAuthApplicationCommand(
            request.DisplayName,
            request.Protocol,
            request.SamlSpEntityId,
            request.SamlAcsUrl,
            request.SamlSpCertificate,
            request.ClientType,
            request.RedirectUrisJson,
            request.PostLogoutRedirectUrisJson,
            request.AllowedScopes,
            request.AllowedGrantTypes,
            request.RequireConsent,
            request.RequirePkce,
            request.LogoUri,
            request.Description,
            request.AccessTokenLifetimeMinutes,
            request.RefreshTokenLifetimeDays
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return BadRequest(new { error = result.Error.Message });

        return CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value);
    }

    /// <summary>
    /// Update an OAuth application
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("oauth_apps.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateOAuthApplicationRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateOAuthApplicationCommand(
            id,
            request.DisplayName,
            request.Protocol,
            request.SamlSpEntityId,
            request.SamlAcsUrl,
            request.SamlSpCertificate,
            request.RedirectUrisJson,
            request.PostLogoutRedirectUrisJson,
            request.AllowedScopes,
            request.AllowedGrantTypes,
            request.RequireConsent,
            request.RequirePkce,
            request.LogoUri,
            request.Description,
            request.AccessTokenLifetimeMinutes,
            request.RefreshTokenLifetimeDays
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Delete an OAuth application
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("oauth_apps.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteOAuthApplicationCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Regenerate the client secret for a confidential OAuth application.
    /// Returns the new secret (shown only once).
    /// </summary>
    [HttpPost("{id}/regenerate-secret")]
    [PermissionRequired("oauth_apps.update")]
    [ProducesResponseType(typeof(RegenerateOAuthSecretResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RegenerateSecret(string id, CancellationToken ct = default)
    {
        var command = new RegenerateOAuthSecretCommand(id);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Ok(result.Value);
    }
}
