using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.ProjectCosts;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.ProjectCosts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/project-cost-allocations")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("project-cost-allocations")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ProjectCostAllocationsController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("project-cost-allocations.view")]
    public async Task<IActionResult> ListBatches(CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetProjectLabourCostBatchesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("project-cost-allocations.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetProjectLabourCostBatchByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("generate")]
    [PermissionRequired("project-cost-allocations.calculate")]
    public async Task<IActionResult> Generate(
        [FromBody] GenerateProjectLabourCostRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GenerateProjectLabourCostAllocationCommand(request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/finalize")]
    [PermissionRequired("project-cost-allocations.approve")]
    public async Task<IActionResult> Finalize(
        string id,
        [FromBody] FinalizeProjectLabourCostRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new FinalizeProjectLabourCostBatchCommand(id, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}/export")]
    [PermissionRequired("project-cost-allocations.view")]
    public async Task<IActionResult> ExportCsv(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new ExportProjectLabourCostCsvQuery(id), ct);
        if (result.IsFailure) return this.ErrorResult(result.Error);
        return File(result.Value.Bytes, "text/csv; charset=utf-8", result.Value.FileName);
    }
}
