using Asp.Versioning;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Templates controller — manages project templates for tenant scaffolding.
///
/// Permissions:
/// - templates.view — browse templates
/// - templates.create — create templates
/// - templates.update — update templates
/// - templates.delete — delete templates
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class TemplatesController : ControllerBase
{
    /// <summary>
    /// List all available project templates.
    /// </summary>
    [HttpGet]
    [PermissionRequired("templates.view")]
    public IActionResult GetAll(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        // In production: query ProjectTemplate entities with filtering
        return Ok(new
        {
            items = Array.Empty<object>(),
            totalCount = 0,
            page,
            pageSize,
        });
    }

    /// <summary>
    /// Get template details by ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [PermissionRequired("templates.view")]
    public IActionResult GetById(Guid id)
    {
        return NotFound();
    }

    /// <summary>
    /// Create a new project template.
    /// </summary>
    [HttpPost]
    [PermissionRequired("templates.create")]
    public IActionResult Create([FromBody] CreateTemplateRequest request)
    {
        var id = Guid.NewGuid();
        return CreatedAtAction(nameof(GetById), new { id }, new { id, request.Name });
    }

    /// <summary>
    /// Update an existing template.
    /// </summary>
    [HttpPut("{id:guid}")]
    [PermissionRequired("templates.update")]
    public IActionResult Update(Guid id, [FromBody] UpdateTemplateRequest request)
    {
        return NoContent();
    }

    /// <summary>
    /// Delete a template.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [PermissionRequired("templates.delete")]
    public IActionResult Delete(Guid id)
    {
        return NoContent();
    }
}

public record CreateTemplateRequest(string Name, string Category, string Description, string BlueprintJson);
public record UpdateTemplateRequest(string Name, string Category, string Description, string BlueprintJson);
