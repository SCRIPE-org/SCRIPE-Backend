using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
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
/// Platform-operator management of a SPECIFIC tenant's identity providers
/// (the "Identity Providers" tab of <c>/tenants/[id]</c>).
/// </summary>
/// <remarks>
/// Hardening: the route is <see cref="PlatformUserOnlyAttribute"/> (user principal with NO home
/// tenant), each action additionally requires the <c>identity_providers.*</c> permission, the
/// encrypted <c>{tenantId}</c> must decrypt via <see cref="IIdEncryptionService.TryDecrypt"/>, and
/// every handler re-verifies that the loaded provider belongs to exactly that tenant, so a tenant
/// principal can never reach this surface and tenant A's providers can never be addressed through
/// tenant B's route.
/// </remarks>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/tenants/{tenantId}/identity-providers")]
[OperationalUserOnly]
[PlatformUserOnly]
[BelongsToModule("Identity")]
[API.Filters.Resource("identity_providers")]
[EnableRateLimiting("per-user")]
public sealed class PlatformTenantIdentityProvidersController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>Initializes a new instance of <see cref="PlatformTenantIdentityProvidersController"/>.</summary>
    public PlatformTenantIdentityProvidersController(
        ISender mediator,
        IIdEncryptionService idEncryption
    )
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    private bool TryResolveTenant(string encryptedTenantId, out Guid tenantId)
    {
        var decrypted = _idEncryption.TryDecrypt(encryptedTenantId);
        tenantId = decrypted ?? Guid.Empty;
        return decrypted.HasValue && decrypted.Value != Guid.Empty;
    }

    /// <summary>Lists the identity providers owned by the given tenant.</summary>
    [HttpGet]
    [PermissionRequired("identity_providers.view")]
    [ProducesResponseType(
        typeof(PagedResult<IdentityProviderListResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAll(
        string tenantId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        if (!TryResolveTenant(tenantId, out var tid))
            return NotFound();

        var result = await _mediator.Send(
            new GetIdentityProvidersQuery(Math.Max(1, page), Math.Clamp(pageSize, 1, 100), search)
            {
                TargetTenantId = tid,
            },
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Gets one identity provider of the given tenant.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("identity_providers.view")]
    [ProducesResponseType(typeof(IdentityProviderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        string tenantId,
        string id,
        CancellationToken ct = default
    )
    {
        if (!TryResolveTenant(tenantId, out var tid))
            return NotFound();

        var result = await _mediator.Send(
            new GetIdentityProviderByIdQuery(id) { TargetTenantId = tid },
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Creates an identity provider owned by the given tenant.</summary>
    [HttpPost]
    [PermissionRequired("identity_providers.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        string tenantId,
        [FromBody] CreateIdentityProviderRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryResolveTenant(tenantId, out var tid))
            return NotFound();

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
        )
        {
            TargetTenantId = tid,
        };

        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetById),
            id => new { tenantId, id },
            id => new { id }
        );
    }

    /// <summary>Updates (or toggles <c>isActive</c> on) an identity provider of the given tenant.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("identity_providers.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        string tenantId,
        string id,
        [FromBody] UpdateIdentityProviderRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryResolveTenant(tenantId, out var tid))
            return NotFound();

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
            TargetTenantId = tid,
        };

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Deletes an identity provider of the given tenant.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("identity_providers.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        string tenantId,
        string id,
        CancellationToken ct = default
    )
    {
        if (!TryResolveTenant(tenantId, out var tid))
            return NotFound();

        var result = await _mediator.Send(
            new DeleteIdentityProviderCommand(id) { TargetTenantId = tid },
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Runs a real, SSRF-safe connection test against an identity provider of the given tenant.</summary>
    [HttpPost("{id}/test-connection")]
    [PermissionRequired("identity_providers.update")]
    [ProducesResponseType(typeof(TestConnectionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TestConnection(
        string tenantId,
        string id,
        CancellationToken ct = default
    )
    {
        if (!TryResolveTenant(tenantId, out var tid))
            return NotFound();

        var result = await _mediator.Send(
            new TestIdentityProviderConnectionCommand(id) { TargetTenantId = tid },
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
