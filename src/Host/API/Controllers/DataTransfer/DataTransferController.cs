using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
using DataTransfer.Application.Commands;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Queries;
using DataTransfer.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.DataTransfer;

/// <summary>
/// SCRIPE Data Exchange Studio API — schema discovery, smart templates, OWASP upload inspection,
/// pre-flight dry-run &amp; hard quota checks, partial-commit single/multi-sheet import,
/// formula-safe exports, mapping presets, and job history dispatched via AstraFlow Mediator.
/// </summary>
[ApiController, ApiVersion("1.0"), Route("api/v{version:apiVersion}/data-transfer")]
[
    BelongsToModule("DataTransfer"),
    API.Filters.Resource("datatransfer.jobs"),
    Authorize,
    OperationalUserOnly,
    EnableRateLimiting("per-user")
]
public sealed class DataTransferController(ISender mediator) : ControllerBase
{
    /// <summary>
    /// Lists all registered Data Exchange entities and caller entitlements.
    /// </summary>
    [HttpGet("entities")]
    [PermissionRequired("datatransfer.jobs.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<DataExchangeEntitySummaryDto>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> ListEntities(
        [FromQuery] bool includeQuotas = true,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new ListDataExchangeEntitiesQuery(includeQuotas), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets the effective column descriptor, custom fields, FLS restrictions, and quota snapshot for an entity.
    /// </summary>
    [HttpGet("entities/{entityKey}/descriptor")]
    [PermissionRequired("datatransfer.jobs.view")]
    [ProducesResponseType(typeof(DataExchangeDescriptorResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDescriptor(string entityKey, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetDataExchangeDescriptorQuery(entityKey), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Generates a localized single-entity or multi-sheet template workbook.
    /// </summary>
    [HttpGet("template")]
    [PermissionRequired("datatransfer.jobs.view")]
    [EnableRateLimiting("export-heavy")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DownloadTemplate(
        [FromQuery] string entityKey,
        [FromQuery] string format = "xlsx",
        [FromQuery] string locale = "en",
        [FromQuery] bool multiSheet = false,
        [FromQuery] string[]? entityKeys = null,
        CancellationToken ct = default
    )
    {
        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        var expandedKeys = entityKeys is { Length: > 0 }
            ? entityKeys
                .SelectMany(k =>
                    k.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    )
                )
                .ToArray()
            : null;

        var result = await mediator.Send(
            new GenerateDataExchangeTemplateQuery(
                entityKey,
                format,
                locale,
                multiSheet,
                expandedKeys
            ),
            ct
        );
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value.Bytes, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>
    /// Validates and stages an uploaded .xlsx, .csv, or .tsv file and returns inferred mappings.
    /// </summary>
    [HttpPost("inspect")]
    [PermissionRequired("datatransfer.jobs.manage")]
    [EnableRateLimiting("export-heavy")]
    [RequestSizeLimit(26_214_400)]
    [RequestFormLimits(MultipartBodyLengthLimit = 26_214_400)]
    [ProducesResponseType(typeof(DataExchangeInspectResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> InspectUpload(
        [FromForm] string entityKey,
        [FromForm] bool multiSheet = false,
        IFormFile? file = null,
        CancellationToken ct = default
    )
    {
        if (file is null || file.Length == 0)
            return this.BadRequestError("A non-empty .xlsx, .csv, or .tsv file is required.");

        await using var rawStream = file.OpenReadStream();
        Stream streamToInspect = rawStream;
        MemoryStream? seekableBuffer = null;
        try
        {
            if (!rawStream.CanSeek)
            {
                seekableBuffer = new MemoryStream();
                await rawStream.CopyToAsync(seekableBuffer, ct);
                seekableBuffer.Position = 0;
                streamToInspect = seekableBuffer;
            }

            var result = await mediator.Send(
                new InspectDataExchangeUploadCommand(
                    entityKey,
                    streamToInspect,
                    file.FileName,
                    multiSheet
                ),
                ct
            );
            return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
        }
        finally
        {
            if (seekableBuffer is not null)
                await seekableBuffer.DisposeAsync();
        }
    }

    /// <summary>
    /// Performs a pre-flight validation and hard quota simulation without committing database writes.
    /// </summary>
    [HttpPost("dry-run")]
    [PermissionRequired("datatransfer.jobs.manage")]
    [EnableRateLimiting("export-heavy")]
    [ProducesResponseType(typeof(DataExchangeDryRunResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> DryRun(
        [FromBody] DataExchangeDryRunRequestDto request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new DryRunDataExchangeQuery(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Executes a single-entity or multi-sheet import synchronously (&lt;= 250 rows) or via background queue.
    /// </summary>
    [HttpPost("import")]
    [PermissionRequired("datatransfer.jobs.manage")]
    [EnableRateLimiting("export-heavy")]
    [ProducesResponseType(typeof(DataExchangeExecuteImportResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExecuteImport(
        [FromBody] DataExchangeExecuteImportRequestDto request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new ExecuteDataExchangeImportCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Streams a formula-safe, FLS-redacted export workbook for the target entity.
    /// </summary>
    [HttpPost("export")]
    [PermissionRequired("datatransfer.jobs.manage")]
    [EnableRateLimiting("export-heavy")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ExecuteExport(
        [FromBody] DataExchangeExportRequestDto request,
        CancellationToken ct = default
    )
    {
        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        var result = await mediator.Send(new ExecuteDataExchangeExportCommand(request), ct);
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value.Bytes, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>
    /// Lists saved column-mapping presets for the caller's tenant.
    /// </summary>
    [HttpGet("presets")]
    [API.Filters.Resource("datatransfer.presets")]
    [PermissionRequired("datatransfer.presets.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<DataExchangeSavedPresetDto>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> ListPresets(
        [FromQuery] string? entityKey = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new ListDataExchangePresetsQuery(entityKey, search), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Creates or updates a saved column-mapping preset for the caller's tenant.
    /// </summary>
    [HttpPost("presets")]
    [API.Filters.Resource("datatransfer.presets")]
    [PermissionRequired("datatransfer.presets.manage")]
    [ProducesResponseType(typeof(DataExchangeSavedPresetDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SavePreset(
        [FromBody] SaveMappingPresetRequestDto request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new SaveDataExchangePresetCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Marks a saved column-mapping preset as the default for its entity within the caller's tenant.
    /// </summary>
    [HttpPost("presets/{id:guid}/default")]
    [API.Filters.Resource("datatransfer.presets")]
    [PermissionRequired("datatransfer.presets.manage")]
    [ProducesResponseType(typeof(DataExchangeSavedPresetDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SetDefaultPreset(Guid id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new SetDefaultDataExchangePresetCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Soft-deletes a saved column-mapping preset for the caller's tenant.
    /// </summary>
    [HttpDelete("presets/{id:guid}")]
    [API.Filters.Resource("datatransfer.presets")]
    [PermissionRequired("datatransfer.presets.manage")]
    public async Task<IActionResult> DeletePreset(Guid id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new DeleteDataExchangePresetCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Lists paginated Data Transfer jobs for the caller's tenant.
    /// </summary>
    [HttpGet("jobs")]
    [PermissionRequired("datatransfer.jobs.view")]
    public async Task<IActionResult> ListJobs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? entityKey = null,
        [FromQuery] string? search = null,
        [FromQuery] DataTransferJobStatus? status = null,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await mediator.Send(
            new ListDataTransferJobsQuery(page, pageSize, entityKey, search, status),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets status and telemetry for a single Data Transfer job.
    /// </summary>
    [HttpGet("jobs/{jobId:guid}")]
    [PermissionRequired("datatransfer.jobs.view")]
    [ProducesResponseType(typeof(DataTransferJobDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetJob(Guid jobId, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetDataTransferJobQuery(jobId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Enqueues an asynchronous formula-safe entity export rendered to blob storage for background download.
    /// </summary>
    [HttpPost("export/jobs")]
    [PermissionRequired("datatransfer.jobs.manage")]
    [EnableRateLimiting("export-heavy")]
    [ProducesResponseType(typeof(DataTransferJobDto), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> EnqueueExport(
        [FromBody] DataExchangeExportRequestDto request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new EnqueueDataExchangeExportCommand(request), ct);
        return result.IsSuccess ? Accepted(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Cancels a queued or running Data Transfer job and reconciles unused quota holds.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/cancel")]
    [PermissionRequired("datatransfer.jobs.manage")]
    [ProducesResponseType(typeof(DataTransferJobDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelJob(Guid jobId, CancellationToken ct = default)
    {
        var result = await mediator.Send(new CancelDataTransferJobCommand(jobId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Downloads the rejected-rows or exported workbook artifact for a Data Transfer job.
    /// </summary>
    [HttpGet("jobs/{jobId:guid}/download/{artifactKind}")]
    [PermissionRequired("datatransfer.jobs.view")]
    [EnableRateLimiting("export-heavy")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DownloadArtifact(
        Guid jobId,
        string artifactKind,
        CancellationToken ct = default
    )
    {
        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        var result = await mediator.Send(
            new DownloadDataExchangeArtifactQuery(jobId, artifactKind),
            ct
        );
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }
}
