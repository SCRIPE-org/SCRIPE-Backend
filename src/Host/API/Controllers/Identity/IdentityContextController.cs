using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.IdentityContext;
using global::Identity.Application.Queries.IdentityContext;
using Microsoft.AspNetCore.Mvc;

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
public class IdentityContextController : ControllerBase
{
    private readonly ISender _mediator;

    public IdentityContextController(ISender mediator)
    {
        _mediator = mediator;
    }

    // ═══════════════════════════════════════════════════════════
    // ACTOR CONTEXT
    // ═══════════════════════════════════════════════════════════

    [HttpGet("actor")]
    [PermissionRequired("identity_context.switch")]
    public async Task<IActionResult> GetActorContext()
    {
        var result = await _mediator.Send(new GetActorContextQuery());
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    [HttpPost("switch")]
    [PermissionRequired("identity_context.switch")]
    public async Task<IActionResult> SwitchTenantContext(
        [FromBody] SwitchTenantContextRequest request
    )
    {
        var result = await _mediator.Send(new SwitchTenantContextCommand(request.TargetTenantId));
        return result.IsSuccess ? Ok() : BadRequest(new { error = result.Error.Message });
    }

    [HttpGet("memberships")]
    [PermissionRequired("identity_context.switch")]
    public async Task<IActionResult> GetTenantMemberships()
    {
        var result = await _mediator.Send(new GetTenantMembershipsQuery());
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════
    // SCOPE GRANTS
    // ═══════════════════════════════════════════════════════════

    [HttpGet("scopes")]
    [PermissionRequired("identity_context.scopes_view")]
    public async Task<IActionResult> GetEffectiveScopes([FromQuery] string[] permissionCodes)
    {
        var result = await _mediator.Send(new GetEffectiveScopesQuery(permissionCodes));
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    [HttpGet("scope-grants")]
    [PermissionRequired("identity_context.scopes_view")]
    public async Task<IActionResult> GetScopeGrants()
    {
        var result = await _mediator.Send(new GetScopeGrantsQuery());
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    [HttpPost("scope-grants")]
    [PermissionRequired("identity_context.scopes_manage")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> GrantScopedAccess([FromBody] GrantScopedAccessCommand command)
    {
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Created(string.Empty, new { id = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    [HttpDelete("scope-grants/{grantId}")]
    [PermissionRequired("identity_context.scopes_manage")]
    public async Task<IActionResult> RevokeScopedAccess(string grantId)
    {
        var result = await _mediator.Send(new RevokeScopedAccessCommand(grantId));
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════
    // DEVICES
    // ═══════════════════════════════════════════════════════════

    [HttpGet("devices")]
    [PermissionRequired("identity_context.devices_manage")]
    public async Task<IActionResult> GetRegisteredDevices()
    {
        var result = await _mediator.Send(new GetRegisteredDevicesQuery());
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    [HttpPost("devices")]
    [PermissionRequired("identity_context.devices_manage")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> RegisterDevice([FromBody] RegisterDeviceCommand command)
    {
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Created(string.Empty, new { id = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    [HttpDelete("devices/{deviceRegistrationId}")]
    [PermissionRequired("identity_context.devices_manage")]
    public async Task<IActionResult> RevokeDevice(string deviceRegistrationId)
    {
        var result = await _mediator.Send(new RevokeDeviceCommand(deviceRegistrationId));
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }
}

public sealed record SwitchTenantContextRequest(string TargetTenantId);
