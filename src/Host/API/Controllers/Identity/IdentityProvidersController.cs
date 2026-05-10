using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.IdentityProvider;
using global::Identity.Application.DTOs.IdentityProvider;
using global::Identity.Application.Queries.IdentityProvider;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Identity Provider management — CRUD for tenant-scoped OIDC/OAuth2 providers.
/// Requires admin authentication and relevant permissions.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/identity-providers")]
[AdminOnly]
[BelongsToModule("Identity")]
public class IdentityProvidersController : ControllerBase
{
    private readonly ISender _mediator;

    public IdentityProvidersController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of identity providers
    /// </summary>
    [HttpGet]
    [PermissionRequired("identity_providers.view")]
    [ProducesResponseType(
        typeof(PagedResult<IdentityProviderListResponse>),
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
        var query = new GetIdentityProvidersQuery(page, pageSize, search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get identity provider by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("identity_providers.view")]
    [ProducesResponseType(typeof(IdentityProviderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetIdentityProviderByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Create a new identity provider
    /// </summary>
    [HttpPost]
    [PermissionRequired("identity_providers.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateIdentityProviderRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateIdentityProviderCommand(
            request.Name,
            request.Slug,
            request.Protocol,
            request.Authority,
            request.AuthorizationEndpoint,
            request.TokenEndpoint,
            request.UserInformationEndpoint,
            request.ClientId,
            request.ClientSecret,
            request.Scopes,
            request.RedirectUri,
            request.SamlIdpEntityId,
            request.SamlSsoUrl,
            request.SamlCertificate,
            request.ClaimMappingJson,
            request.EnabledForAdmins,
            request.EnabledForUsers,
            request.IconUrl,
            request.ButtonColor,
            request.ButtonLabel,
            request.DisplayOrder
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update an identity provider
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("identity_providers.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateIdentityProviderRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateIdentityProviderCommand(
            id,
            request.Name,
            request.Slug,
            request.Protocol,
            request.Authority,
            request.AuthorizationEndpoint,
            request.TokenEndpoint,
            request.UserInformationEndpoint,
            request.ClientId,
            request.ClientSecret,
            request.Scopes,
            request.RedirectUri,
            request.SamlIdpEntityId,
            request.SamlSsoUrl,
            request.SamlCertificate,
            request.ClaimMappingJson,
            request.EnabledForAdmins,
            request.EnabledForUsers,
            request.IconUrl,
            request.ButtonColor,
            request.ButtonLabel,
            request.DisplayOrder
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Delete an identity provider
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("identity_providers.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteIdentityProviderCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Test connection to an identity provider's authority.
    /// </summary>
    [HttpPost("{id}/test-connection")]
    [PermissionRequired("identity_providers.update")]
    [ProducesResponseType(typeof(TestConnectionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TestConnection(string id, CancellationToken ct = default)
    {
        var command = new TestIdentityProviderConnectionCommand(id);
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
