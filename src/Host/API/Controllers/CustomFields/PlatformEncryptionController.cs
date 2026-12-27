using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// SuperUser endpoints for monitoring and inspecting the global platform encryption keyring.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/system/security/crypto")]
[BelongsToModule("CustomFields")]
[API.Filters.Resource("system.security")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class PlatformEncryptionController : ControllerBase
{
    private readonly ISender _mediator;

    public PlatformEncryptionController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets global platform keyring status and active/decommissioned version catalogue.
    /// </summary>
    [HttpGet("keyring")]
    [PermissionRequired("system.security.manage")]
    [ProducesResponseType(typeof(PlatformKeyStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetKeyring(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetPlatformKeyringStatusQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Platform SuperUser endpoint to initiate or resume a cluster-wide rewrap migration.
    /// </summary>
    [HttpPost("cluster-rewrap")]
    [PermissionRequired("system.security.manage")]
    [ProducesResponseType(typeof(MigrationSessionDto), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> StartClusterRewrap(
        [FromBody] StartClusterRewrapMigrationCommand command,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Accepted(result.Value) : this.ErrorResult(result.Error);
    }
}
