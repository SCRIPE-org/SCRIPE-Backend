using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.IdentityProvider;
using global::Identity.Application.DTOs.IdentityProvider;
using global::Identity.Application.Queries.IdentityProvider;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Identity Provider management — CRUD for tenant-scoped OIDC/OAuth2 providers.
/// Requires user authentication and relevant permissions.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/identity-providers")]
[OperationalUserOnly]
[BelongsToModule("Identity")]
[API.Filters.Resource("identity_providers")]
[EnableRateLimiting("per-user")]
public sealed class IdentityProvidersController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="IdentityProvidersController"/>.</summary>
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
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetIdentityProvidersQuery(page, pageSize, search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new identity provider
    /// </summary>
    [HttpPost]
    [PermissionRequired("identity_providers.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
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
            request.EnabledForOperationalUsers,
            request.EnabledForCustomerAccounts,
            request.IconUrl,
            request.ButtonColor,
            request.ButtonLabel,
            request.DisplayOrder,
            request.IsActive,
            request.TrustIdpMfa
        );

        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetById),
            id => new { id },
            id => new { id }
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
            request.EnabledForOperationalUsers,
            request.EnabledForCustomerAccounts,
            request.IconUrl,
            request.ButtonColor,
            request.ButtonLabel,
            request.DisplayOrder,
            request.IsActive,
            request.TrustIdpMfa
        )
        {
            RowVersion = request.RowVersion,
        };

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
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

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Test connection to an identity provider's authority.
    /// </summary>
    [HttpPost("{id}/test-connection")]
    [PermissionRequired("identity_providers.update")]
    [ProducesResponseType(typeof(TestConnectionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TestConnection(string id, CancellationToken ct = default)
    {
        var command = new TestIdentityProviderConnectionCommand(id);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }
}
