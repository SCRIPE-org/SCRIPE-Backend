using API.Extensions;
using API.Helpers;
using Core.Application.Authorization;
using global::Identity.Application.Commands.Role;
using global::Identity.Application.DTOs.Role;
using global::Identity.Application.Queries.Role;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="RolesController"/> exposing tenant-agnostic curated role templates.
/// </summary>
public sealed partial class RolesController
{
    /// <summary>
    /// Lists curated enterprise role templates filtered by the active tenant's enabled Edition features.
    /// </summary>
    [HttpGet("templates")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(List<RoleTemplateResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRoleTemplates([FromQuery] string? category = null)
    {
        var result = await _mediator.Send(new GetRoleTemplatesQuery(category));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Creates a tenant-scoped role from a curated enterprise role template with per-action record scopes.
    /// </summary>
    [HttpPost("from-template")]
    [PermissionRequired("roles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateRoleFromTemplate(
        [FromBody] CreateRoleFromTemplateRequest request
    )
    {
        var command = new CreateRoleFromTemplateCommand(
            TemplateKey: request.TemplateKey,
            NameEn: request.NameEn,
            NameAr: request.NameAr,
            Code: request.Code,
            DescriptionEn: request.DescriptionEn,
            DescriptionAr: request.DescriptionAr,
            TenantId: request.TenantId,
            Priority: request.Priority
        )
        {
            StepUpToken = HttpContext?.Request?.Headers["X-Sudo-Token"].FirstOrDefault(),
        };

        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentCreatedResult(
            $"/api/roles/{result.Value}",
            new { id = result.Value },
            result.IsReplay()
        );
    }
}
