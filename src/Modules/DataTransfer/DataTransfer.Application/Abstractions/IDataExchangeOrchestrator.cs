using Core.Application.Common;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Application.Abstractions;

/// <summary>
/// Central application orchestrator for SCRIPE Data Exchange Studio:
/// schema discovery, multi-tab templates, OWASP upload inspection, dry-run & hard quota gates,
/// partial-commit single/multi-sheet imports, formula-safe exports, presets, and artifact cleanup.
/// </summary>
public interface IDataExchangeOrchestrator
{
    Task<Result<IReadOnlyList<DataExchangeEntitySummaryDto>>> ListEntitiesAsync(
        CancellationToken ct = default
    );

    Task<Result<DataExchangeDescriptorResponseDto>> GetEntityDescriptorAsync(
        string entityKey,
        CancellationToken ct = default
    );

    Task<Result<DataExchangeBinaryFile>> GenerateTemplateAsync(
        string entityKey,
        string format,
        string locale,
        bool multiSheet,
        IReadOnlyList<string>? entityKeys,
        CancellationToken ct = default
    );

    Task<Result<DataExchangeInspectResponseDto>> InspectUploadAsync(
        string entityKey,
        Stream fileStream,
        string fileName,
        bool multiSheet,
        CancellationToken ct = default
    );

    Task<Result<DataExchangeDryRunResponseDto>> DryRunAsync(
        DataExchangeDryRunRequestDto request,
        CancellationToken ct = default
    );

    Task<Result<DataExchangeExecuteImportResponseDto>> ExecuteImportAsync(
        DataExchangeExecuteImportRequestDto request,
        CancellationToken ct = default
    );

    Task<Result<DataExchangeBinaryFile>> ExecuteExportAsync(
        DataExchangeExportRequestDto request,
        CancellationToken ct = default
    );

    Task<Result<DataTransferJobDto>> EnqueueExportAsync(
        DataExchangeExportRequestDto request,
        CancellationToken ct = default
    );

    Task<Result<DataTransferJobDto>> CancelJobAsync(
        Guid jobId,
        CancellationToken ct = default
    );

    Task<Result<IReadOnlyList<DataExchangeSavedPresetDto>>> ListPresetsAsync(
        string? entityKey,
        string? search = null,
        CancellationToken ct = default
    );

    Task<Result<DataExchangeSavedPresetDto>> SavePresetAsync(
        SaveMappingPresetRequestDto request,
        CancellationToken ct = default
    );

    Task<Result> DeletePresetAsync(Guid presetId, CancellationToken ct = default);

    Task<Result<PagedResult<DataTransferJobDto>>> ListJobsAsync(
        int page,
        int pageSize,
        string? entityKey,
        string? search = null,
        DataTransferJobStatus? status = null,
        CancellationToken ct = default
    );

    Task<Result<DataTransferJobDto>> GetJobAsync(Guid jobId, CancellationToken ct = default);

    Task<Result<DataExchangeStreamFile>> DownloadArtifactAsync(
        Guid jobId,
        string artifactKind,
        CancellationToken ct = default
    );

    Task<bool> ProcessSingleJobAsync(Guid jobId, CancellationToken ct = default);

    Task<int> ProcessPendingJobsAsync(CancellationToken ct = default);

    Task<int> CleanupExpiredArtifactsAsync(CancellationToken ct = default);
}
