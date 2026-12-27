using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
using DataTransfer.Application.Commands;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.DataTransfer;

/// <summary>
/// SCRIPE Reporting Engine API — catalog discovery, synchronous or queued report generation
/// across PDF/XLSX/CSV/TSV/JSON formats, and gated background report artifact downloads.
/// </summary>
[ApiController, ApiVersion("1.0"), Route("api/v{version:apiVersion}/reports")]
[
    BelongsToModule("DataTransfer"),
    API.Filters.Resource("datatransfer"),
    Authorize,
    OperationalUserOnly,
    EnableRateLimiting("export-heavy"),
    ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)
]
public sealed class ReportsController(ISender mediator) : ControllerBase
{
    /// <summary>
    /// Lists all registered report definitions visible to the caller's tenant, edition, and permissions.
    /// </summary>
    [HttpGet("catalog")]
    [PermissionRequired("datatransfer.jobs.view")]
    [ProducesResponseType(typeof(IReadOnlyList<ReportCatalogItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCatalog(CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetReportCatalogQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Generates a branded report synchronously (200 OK file stream) when within sync row thresholds,
    /// or enqueues an asynchronous report job (202 Accepted) when above threshold or background-requested.
    /// </summary>
    [HttpPost("generate")]
    [PermissionRequired("datatransfer.jobs.manage")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(DataTransferJobDto), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Generate(
        [FromBody] GenerateReportRequestDto request,
        CancellationToken ct = default
    )
    {
        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        var result = await mediator.Send(new GenerateReportCommand(request), ct);
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        if (result.Value.ExecutedSynchronously && result.Value.File is { } file)
        {
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(file.Content, file.ContentType, file.FileName);
        }

        return Accepted(result.Value.QueuedJob);
    }

    /// <summary>
    /// Streams a generated report artifact for a completed asynchronous report job.
    /// </summary>
    [HttpGet("jobs/{id:guid}/download")]
    [PermissionRequired("datatransfer.jobs.view")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> DownloadReportJob(Guid id, CancellationToken ct = default)
    {
        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        var result = await mediator.Send(new DownloadReportJobQuery(id), ct);
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }
}
