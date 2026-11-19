using AstraFlow.Mapper;
using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapping definitions for DataTransfer projections using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct scalar property assignments with zero runtime allocation overhead.
/// </summary>
public static partial class DataTransferMaps
{
    /// <summary>
    /// Maps a <see cref="DataTransferJobModel"/> to a <see cref="DataTransferJobDto"/>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial DataTransferJobDto ToJobResponse(this DataTransferJobModel model);

    /// <summary>
    /// Maps a <see cref="DataExchangeSavedPresetModel"/> to a <see cref="DataExchangeSavedPresetDto"/>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial DataExchangeSavedPresetDto ToPresetResponse(
        this DataExchangeSavedPresetModel model
    );

    public static Guid IdentityGuid(Guid value) => value;

    public static DataTransferJobKind IdentityJobKind(DataTransferJobKind value) => value;

    public static DataTransferJobStatus IdentityJobStatus(DataTransferJobStatus value) => value;

    public static DataExchangeImportMode IdentityImportMode(DataExchangeImportMode value) => value;

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static IReadOnlyList<DataExchangeColumnMapping> IdentityMappings(
        IReadOnlyList<DataExchangeColumnMapping> value
    ) => value;

    /// <summary>
    /// Converts domain entity <see cref="DataTransferJob"/> into <see cref="DataTransferJobModel"/>
    /// for zero-allocation compile-time generated mapping.
    /// </summary>
    public static DataTransferJobModel ToModel(this DataTransferJob job)
    {
        ArgumentNullException.ThrowIfNull(job);

        return new DataTransferJobModel
        {
            Id = job.Id,
            Kind = job.Kind,
            EntityKey = job.EntityKey,
            IsMultiSheet = job.IsMultiSheet,
            ImportMode = job.ImportMode,
            OnboardingMode = job.OnboardingMode,
            FileFormat = job.FileFormat,
            OriginalFileName = job.OriginalFileName,
            Status = job.Status,
            TotalRows = job.TotalRows,
            ProcessedRows = job.ProcessedRows,
            ProgressPercent =
                job.TotalRows > 0
                    ? Math.Clamp((int)Math.Round(job.ProcessedRows * 100.0 / job.TotalRows), 0, 100)
                    : (
                        job.Status
                            is DataTransferJobStatus.Completed
                                or DataTransferJobStatus.CompletedWithErrors
                            ? 100
                            : 0
                    ),
            ValidRows = job.ValidRows,
            CommittedRows = job.CommittedRows,
            CreatedRows = job.CreatedRows,
            UpdatedRows = job.UpdatedRows,
            RejectedRows = job.RejectedRows,
            ErrorSummary = job.ErrorSummary,
            HasRejectedWorkbook = !string.IsNullOrWhiteSpace(job.RejectedBlobKey),
            HasExportWorkbook = !string.IsNullOrWhiteSpace(job.ExportBlobKey),
            CreatedAt = job.CreatedAt,
            StartedAtUtc = job.StartedAtUtc,
            CompletedAtUtc = job.CompletedAtUtc,
            ExpiresAtUtc = job.ExpiresAtUtc,
        };
    }

    /// <summary>
    /// Maps a <see cref="DataTransferJob"/> directly to a <see cref="DataTransferJobDto"/> via <see cref="ToModel(DataTransferJob)"/>.
    /// </summary>
    public static DataTransferJobDto ToJobDto(this DataTransferJob job) =>
        job.ToModel().ToJobResponse();

    /// <summary>
    /// Converts domain entity <see cref="SavedMappingPreset"/> into <see cref="DataExchangeSavedPresetModel"/>
    /// for zero-allocation compile-time generated mapping.
    /// </summary>
    public static DataExchangeSavedPresetModel ToModel(
        this SavedMappingPreset entity,
        IReadOnlyList<DataExchangeColumnMapping> mappings,
        DataExchangeImportMode mode
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(mappings);

        return new DataExchangeSavedPresetModel
        {
            Id = entity.Id,
            EntityKey = entity.EntityKey,
            Name = entity.Name,
            ImportMode = mode,
            Mappings = mappings,
            IsDefault = entity.IsDefault,
            CreatedAt = entity.CreatedAt,
        };
    }

    /// <summary>
    /// Maps a <see cref="SavedMappingPreset"/> directly to a <see cref="DataExchangeSavedPresetDto"/>
    /// via <see cref="ToModel(SavedMappingPreset, IReadOnlyList{DataExchangeColumnMapping}, DataExchangeImportMode)"/>.
    /// </summary>
    public static DataExchangeSavedPresetDto ToPresetDto(
        this SavedMappingPreset entity,
        IReadOnlyList<DataExchangeColumnMapping> mappings,
        DataExchangeImportMode mode
    ) => entity.ToModel(mappings, mode).ToPresetResponse();
}
