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
    // In-memory store — in production replace with DbContext
    private static readonly List<TemplateRecord> _templates = [];
    private static readonly object _lock = new();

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
        pageSize = Math.Min(pageSize, 100);
        lock (_lock)
        {
            var query = _templates.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(t => t.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    t.Description.Contains(search, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(category))
                query = query.Where(t => t.Category.Equals(category, StringComparison.OrdinalIgnoreCase));

            var ordered = query.OrderByDescending(t => t.CreatedAt);
            var total = ordered.Count();
            var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Ok(new { items, totalCount = total, page, pageSize });
        }
    }

    /// <summary>
    /// Get template details by ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [PermissionRequired("templates.view")]
    public IActionResult GetById(Guid id)
    {
        lock (_lock)
        {
            var template = _templates.FirstOrDefault(t => t.Id == id);
            return template != null ? Ok(template) : NotFound();
        }
    }

    /// <summary>
    /// Create a new project template.
    /// </summary>
    [HttpPost]
    [PermissionRequired("templates.create")]
    public IActionResult Create([FromBody] CreateTemplateRequest request)
    {
        var template = new TemplateRecord
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Category = request.Category,
            Description = request.Description,
            BlueprintJson = request.BlueprintJson,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        lock (_lock) { _templates.Add(template); }
        return CreatedAtAction(nameof(GetById), new { id = template.Id }, template);
    }

    /// <summary>
    /// Update an existing template.
    /// </summary>
    [HttpPut("{id:guid}")]
    [PermissionRequired("templates.update")]
    public IActionResult Update(Guid id, [FromBody] UpdateTemplateRequest request)
    {
        lock (_lock)
        {
            var template = _templates.FirstOrDefault(t => t.Id == id);
            if (template == null) return NotFound();

            template.Name = request.Name;
            template.Category = request.Category;
            template.Description = request.Description;
            template.BlueprintJson = request.BlueprintJson;
            template.UpdatedAt = DateTime.UtcNow;

            return Ok(template);
        }
    }

    /// <summary>
    /// Delete a template.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [PermissionRequired("templates.delete")]
    public IActionResult Delete(Guid id)
    {
        lock (_lock) { _templates.RemoveAll(t => t.Id == id); }
        return NoContent();
    }
}

public record CreateTemplateRequest(string Name, string Category, string Description, string BlueprintJson);
public record UpdateTemplateRequest(string Name, string Category, string Description, string BlueprintJson);

public class TemplateRecord
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string BlueprintJson { get; set; } = "{}";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
