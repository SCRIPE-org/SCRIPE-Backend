using Core.Application.Authorization;
using Identity.Application.Commands.Site;
using Identity.Application.DTOs.Site;
using Identity.Application.Queries.Site;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[AdminOnly]
public class SitesController : ControllerBase
{
    private readonly IMediator _mediator;

    public SitesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of sites
    /// </summary>
    [HttpGet]
    [PermissionRequired("sites.view")]
    public async Task<IActionResult> GetSites(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? parentSiteId = null)
    {
        var query = new GetSitesQuery(page, pageSize, search, parentSiteId);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get site hierarchy tree
    /// </summary>
    [HttpGet("tree")]
    [PermissionRequired("sites.view")]
    public async Task<IActionResult> GetSiteHierarchy([FromQuery] string? rootSiteId = null)
    {
        var query = new GetSiteHierarchyQuery(rootSiteId);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Create a new site
    /// </summary>
    [HttpPost]
    [PermissionRequired("sites.create")]
    public async Task<IActionResult> CreateSite([FromBody] CreateSiteRequest request)
    {
        var command = new CreateSiteCommand(
            request.Name,
            request.Code,
            request.ParentSiteId,
            request.Description,
            request.Address
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message })
            };
        }

        return Created($"/api/sites/{result.Value}", new { id = result.Value });
    }

    /// <summary>
    /// Update a site
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("sites.update")]
    public async Task<IActionResult> UpdateSite(string id, [FromBody] UpdateSiteRequest request)
    {
        var command = new UpdateSiteCommand(
            id,
            request.Name,
            request.Description,
            request.Address,
            request.IsActive ?? true
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }
}
