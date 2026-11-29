using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.IdentityContext;
using global::Identity.Application.Queries.IdentityContext;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Wave 2A-02: Identity Context Extensions — actor/tenant context, ad-hoc scope grants,
/// and multi-device management endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/identity-context")]
[AdminOnly]
[BelongsToModule("Identity")]
[API.Filters.Resource("identity_context")]
[EnableRateLimiting("per-user")]
public sealed class IdentityContextController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="IdentityContextController"/>.</summary>
    public IdentityContextController(ISender mediator)
    {
        _mediator = mediator;
    }

    // ═══════════════════════════════════════════════════════════
    // ACTOR CONTEXT
    // ═══════════════════════════════════════════════════════════

    /// <summary>Retrieves the current actor and active tenant context.</summary>
    [HttpGet("actor")]
    [PermissionRequired("identity_context.switch")]
    public async Task<IActionResult> GetActorContext()
    {
        var result = await _mediator.Send(new GetActorContextQuery());
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Switches the active tenant context for the current administrator.</summary>
    [HttpPost("switch")]
    [PermissionRequired("identity_context.switch")]
    public async Task<IActionResult> SwitchTenantContext(
        [FromBody] SwitchTenantContextRequest request
    )
    {
        var result = await _mediator.Send(new SwitchTenantContextCommand(request.TargetTenantId));
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>Lists all tenant memberships available to the current administrator.</summary>
    [HttpGet("memberships")]
    [PermissionRequired("identity_context.switch")]
    public async Task<IActionResult> GetTenantMemberships()
    {
        var result = await _mediator.Send(new GetTenantMembershipsQuery());
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ═══════════════════════════════════════════════════════════
    // SCOPE GRANTS
    // ═══════════════════════════════════════════════════════════

    /// <summary>Evaluates effective data scopes for the requested permission codes.</summary>
    [HttpGet("scopes")]
    [PermissionRequired("identity_context.scopes_view")]
    public async Task<IActionResult> GetEffectiveScopes([FromQuery] string[] permissionCodes)
    {
        var result = await _mediator.Send(new GetEffectiveScopesQuery(permissionCodes));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Lists active ad-hoc scope grants for the current tenant context.</summary>
    [HttpGet("scope-grants")]
    [PermissionRequired("identity_context.scopes_view")]
    public async Task<IActionResult> GetScopeGrants()
    {
        var result = await _mediator.Send(new GetScopeGrantsQuery());
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Creates an ad-hoc scoped access grant.</summary>
    [HttpPost("scope-grants")]
    [PermissionRequired("identity_context.scopes_manage")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> GrantScopedAccess([FromBody] GrantScopedAccessCommand command)
    {
        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentCreatedResult(
            string.Empty,
            new { id = result.Value },
            result.IsReplay()
        );
    }

    /// <summary>Revokes an existing ad-hoc scope grant.</summary>
    [HttpDelete("scope-grants/{grantId}")]
    [PermissionRequired("identity_context.scopes_manage")]
    public async Task<IActionResult> RevokeScopedAccess(string grantId)
    {
        var result = await _mediator.Send(new RevokeScopedAccessCommand(grantId));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Creates an operational scope grant.</summary>
    [HttpPost("operational-scope-grants")]
    [PermissionRequired("identity_context.scopes_manage")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> GrantOperationalScope(
        [FromBody] GrantOperationalScopeCommand command
    )
    {
        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentCreatedResult(
            string.Empty,
            new { id = result.Value },
            result.IsReplay()
        );
    }

    /// <summary>Revokes an existing operational scope grant.</summary>
    [HttpDelete("operational-scope-grants/{grantId}")]
    [PermissionRequired("identity_context.scopes_manage")]
    public async Task<IActionResult> RevokeOperationalScope(string grantId)
    {
        var result = await _mediator.Send(new RevokeOperationalScopeCommand(grantId));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // ═══════════════════════════════════════════════════════════
    // DEVICES
    // ═══════════════════════════════════════════════════════════

    /// <summary>Lists registered trusted devices for the current actor.</summary>
    [HttpGet("devices")]
    [PermissionRequired("identity_context.devices_manage")]
    public async Task<IActionResult> GetRegisteredDevices()
    {
        var result = await _mediator.Send(new GetRegisteredDevicesQuery());
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Registers a new trusted device for the current actor.</summary>
    [HttpPost("devices")]
    [PermissionRequired("identity_context.devices_manage")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> RegisterDevice([FromBody] RegisterDeviceCommand command)
    {
        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentCreatedResult(
            string.Empty,
            new { id = result.Value },
            result.IsReplay()
        );
    }

    /// <summary>Revokes a registered trusted device.</summary>
    [HttpDelete("devices/{deviceRegistrationId}")]
    [PermissionRequired("identity_context.devices_manage")]
    public async Task<IActionResult> RevokeDevice(string deviceRegistrationId)
    {
        var result = await _mediator.Send(new RevokeDeviceCommand(deviceRegistrationId));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
