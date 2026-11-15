using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.Commands.TenantDomain;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.TenantDomain;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="TenantsController"/> covering custom and system domain management.
/// </summary>
public sealed partial class TenantsController
{
    // ═══════════════════════════════════════════════════════════════
    //  DOMAIN MANAGEMENT
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Gets all custom and system domains configured for a tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <returns>A list of domains belonging to the specified tenant.</returns>
    [HttpGet("{id}/domains")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(TenantDomainsListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantDomains(string id)
    {
        var result = await _mediator.Send(new GetTenantDomainsQuery(id));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Adds a custom domain to a tenant. Requires the Tenancy.CustomDomain.Enabled feature.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="request">The custom domain creation payload.</param>
    /// <returns>The created tenant domain details.</returns>
    [HttpPost("{id}/domains")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(TenantDomainResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddTenantDomain(
        string id,
        [FromBody] AddTenantDomainRequest request
    )
    {
        var result = await _mediator.Send(
            new AddTenantDomainCommand(
                id,
                request.Domain,
                request.RedirectTo,
                request.RedirectStatusCode
            )
        );
        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetTenantDomains),
            new { id }
        );
    }

    /// <summary>
    /// Updates custom domain settings such as redirect target and HTTP status code.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="domainId">The encrypted domain identifier.</param>
    /// <param name="request">The domain update payload.</param>
    /// <returns>The updated tenant domain details.</returns>
    [HttpPut("{id}/domains/{domainId}")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(TenantDomainResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateTenantDomain(
        string id,
        string domainId,
        [FromBody] UpdateTenantDomainRequest request
    )
    {
        var result = await _mediator.Send(
            new UpdateTenantDomainCommand(
                id,
                domainId,
                request.RowVersion,
                request.RedirectTo,
                request.RedirectStatusCode
            )
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Removes a custom domain from a tenant. Auto-generated domains cannot be removed.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="domainId">The encrypted domain identifier.</param>
    /// <returns>No content when removal succeeds.</returns>
    [HttpDelete("{id}/domains/{domainId}")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RemoveTenantDomain(string id, string domainId)
    {
        var result = await _mediator.Send(new RemoveTenantDomainCommand(id, domainId));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Sets a verified domain as the primary domain for a tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="domainId">The encrypted domain identifier.</param>
    /// <returns>No content when the primary domain is updated.</returns>
    [HttpPut("{id}/domains/{domainId}/primary")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SetPrimaryDomain(string id, string domainId)
    {
        var result = await _mediator.Send(new SetPrimaryDomainCommand(id, domainId));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Verifies a custom domain's DNS configuration.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="domainId">The encrypted domain identifier.</param>
    /// <returns>The verified tenant domain status.</returns>
    [HttpPost("{id}/domains/{domainId}/verify")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(TenantDomainResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifyTenantDomain(string id, string domainId)
    {
        var result = await _mediator.Send(new VerifyTenantDomainCommand(id, domainId));
        return this.ToIdempotentOkResult(result);
    }
}
