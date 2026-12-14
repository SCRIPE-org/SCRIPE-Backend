using Core.Application.Common;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Application.Abstractions;

/// <summary>
/// Central application orchestrator for SCRIPE Data Exchange Studio:
/// schema discovery, multi-tab templates, OWASP upload inspection, dry-run &amp; hard quota gates,
/// partial-commit single/multi-sheet imports, formula-safe exports, presets, and artifact cleanup.
/// </summary>
public interface IDataExchangeOrchestrator
{
    /// <summary>Lists all Data Exchange entities accessible to the current tenant caller.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Summary descriptors for accessible entities.</returns>
    Task<Result<IReadOnlyList<DataExchangeEntitySummaryDto>>> ListEntitiesAsync(
        CancellationToken ct = default
    ) => ListEntitiesAsync(includeQuotas: true, ct);

    /// <summary>Lists all Data Exchange entities accessible to the current tenant caller, optionally skipping quota snapshots.</summary>
    /// <param name="includeQuotas">When <c>false</c>, omits quota lookups on read-only catalog checks.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Summary descriptors for accessible entities.</returns>
    Task<Result<IReadOnlyList<DataExchangeEntitySummaryDto>>> ListEntitiesAsync(
        bool includeQuotas,
        CancellationToken ct = default
    );

    /// <summary>Gets effective metadata, custom fields, restrictions, and quota snapshot for an entity.</summary>
    /// <param name="entityKey">Target entity key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Effective descriptor payload or failure result.</returns>
    Task<Result<DataExchangeDescriptorResponseDto>> GetEntityDescriptorAsync(
        string entityKey,
        CancellationToken ct = default
    );

    /// <summary>Generates a localized single-entity or topologically ordered multi-sheet template workbook.</summary>
    /// <param name="entityKey">Primary entity key.</param>
    /// <param name="format">Requested file format.</param>
    /// <param name="locale">Requested column header locale.</param>
    /// <param name="multiSheet">Whether to include related multi-sheet tabs.</param>
    /// <param name="entityKeys">Optional explicit entity key list.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Binary template file or failure result.</returns>
    Task<Result<DataExchangeBinaryFile>> GenerateTemplateAsync(
        string entityKey,
        string format,
        string locale,
        bool multiSheet,
        IReadOnlyList<string>? entityKeys,
        CancellationToken ct = default
    );

    /// <summary>Validates and inspects an uploaded spreadsheet file and returns suggested column mappings.</summary>
    /// <param name="entityKey">Primary entity key.</param>
    /// <param name="fileStream">Uploaded file content stream.</param>
    /// <param name="fileName">Original file name.</param>
    /// <param name="multiSheet">Whether to detect entities across multiple sheets.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Inspection response with upload identifier and sheet suggestions.</returns>
    Task<Result<DataExchangeInspectResponseDto>> InspectUploadAsync(
        string entityKey,
        Stream fileStream,
        string fileName,
        bool multiSheet,
        CancellationToken ct = default
    );

    /// <summary>Evaluates row validation, custom fields, and quota capacity for a staged upload without committing.</summary>
    /// <param name="request">Dry-run parameters and column mappings.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Dry-run summary and sample validation errors.</returns>
    Task<Result<DataExchangeDryRunResponseDto>> DryRunAsync(
        DataExchangeDryRunRequestDto request,
        CancellationToken ct = default
    );

    /// <summary>Executes or enqueues a single-entity or multi-sheet import job.</summary>
    /// <param name="request">Import execution request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Execution result or queued job identifier.</returns>
    Task<Result<DataExchangeExecuteImportResponseDto>> ExecuteImportAsync(
        DataExchangeExecuteImportRequestDto request,
        CancellationToken ct = default
    );

    /// <summary>Executes a synchronous formula-safe export for an entity.</summary>
    /// <param name="request">Export filter and column selection request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Binary export file or failure result.</returns>
    Task<Result<DataExchangeBinaryFile>> ExecuteExportAsync(
        DataExchangeExportRequestDto request,
        CancellationToken ct = default
    );

    /// <summary>Enqueues an asynchronous export job for background generation.</summary>
    /// <param name="request">Export request payload.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Queued job metadata DTO.</returns>
    Task<Result<DataTransferJobDto>> EnqueueExportAsync(
        DataExchangeExportRequestDto request,
        CancellationToken ct = default
    );

    /// <summary>Requests cancellation for a queued or running transfer job.</summary>
    /// <param name="jobId">Job identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated job DTO.</returns>
    Task<Result<DataTransferJobDto>> CancelJobAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>Lists saved mapping presets for the current tenant.</summary>
    /// <param name="entityKey">Optional entity filter.</param>
    /// <param name="search">Optional search term.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Saved mapping presets.</returns>
    Task<Result<IReadOnlyList<DataExchangeSavedPresetDto>>> ListPresetsAsync(
        string? entityKey,
        string? search = null,
        CancellationToken ct = default
    );

    /// <summary>Creates or updates a saved column mapping preset.</summary>
    /// <param name="request">Preset payload.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Saved preset DTO.</returns>
    Task<Result<DataExchangeSavedPresetDto>> SavePresetAsync(
        SaveMappingPresetRequestDto request,
        CancellationToken ct = default
    );

    /// <summary>Sets a saved mapping preset as default for its entity.</summary>
    /// <param name="presetId">Preset identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated preset DTO.</returns>
    Task<Result<DataExchangeSavedPresetDto>> SetDefaultPresetAsync(
        Guid presetId,
        CancellationToken ct = default
    );

    /// <summary>Soft-deletes a saved mapping preset.</summary>
    /// <param name="presetId">Preset identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Completion result.</returns>
    Task<Result> DeletePresetAsync(Guid presetId, CancellationToken ct = default);

    /// <summary>Returns paged job history for the current tenant.</summary>
    /// <param name="page">1-based page index.</param>
    /// <param name="pageSize">Requested page size.</param>
    /// <param name="entityKey">Optional entity filter.</param>
    /// <param name="search">Optional text search.</param>
    /// <param name="status">Optional status filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Paged job DTO collection.</returns>
    Task<Result<PagedResult<DataTransferJobDto>>> ListJobsAsync(
        int page,
        int pageSize,
        string? entityKey,
        string? search = null,
        DataTransferJobStatus? status = null,
        CancellationToken ct = default
    );

    /// <summary>Gets details for a single transfer job.</summary>
    /// <param name="jobId">Job identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Job status DTO.</returns>
    Task<Result<DataTransferJobDto>> GetJobAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>Streams a rejected-rows or exported artifact file for a transfer job.</summary>
    /// <param name="jobId">Job identifier.</param>
    /// <param name="artifactKind">Artifact kind (<c>rejected</c> or <c>export</c>).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Stream artifact descriptor.</returns>
    Task<Result<DataExchangeStreamFile>> DownloadArtifactAsync(
        Guid jobId,
        string artifactKind,
        CancellationToken ct = default
    );

    /// <summary>Executes a single queued background transfer job.</summary>
    /// <param name="jobId">Queued job identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>true</c> if executed without cancellation.</returns>
    Task<bool> ProcessSingleJobAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>Polls and executes pending queued transfer jobs.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Number of jobs processed.</returns>
    Task<int> ProcessPendingJobsAsync(CancellationToken ct = default);

    /// <summary>Purges expired staging, rejected, and export blobs older than 24 hours.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Count of cleaned job records.</returns>
    Task<int> CleanupExpiredArtifactsAsync(CancellationToken ct = default);
}
