using System.Text.Json.Serialization;
using AstraFlow.Mapper;
using AstraFlow.Security;
using Core.Application.DataExchange;
using DataTransfer.Application.Mapping;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Application.DTOs;

/// <summary>
/// Summary projection of a registered Data Exchange entity and caller capability flags.
/// </summary>
public sealed record DataExchangeEntitySummaryDto(
    string EntityKey,
    string OwningModule,
    string DisplayNameEn,
    string DisplayNameAr,
    string DescriptionEn,
    string DescriptionAr,
    bool SupportsBulkAutoCreateLookup,
    bool SupportsIdentityOnboardingModes,
    IReadOnlyList<DataExchangeImportMode> SupportedModes,
    IReadOnlyList<string> ParentEntityKeys,
    int? RemainingQuotaSlots,
    int? QuotaMaxLimit,
    bool IsImportFeatureEnabled,
    bool IsExportFeatureEnabled,
    bool CanImport,
    bool CanExport,
    IReadOnlyList<string> RelatedMultiSheetEntityKeys
);

/// <summary>
/// Effective schema descriptor, custom fields, FLS restrictions, and quota snapshot for an entity.
/// </summary>
public sealed record DataExchangeDescriptorResponseDto(
    DataExchangeEntityDescriptor Descriptor,
    int? QuotaUsed,
    int? QuotaReserved,
    int? QuotaMaxLimit,
    int? QuotaRemainingSlots,
    bool IsQuotaEnforced,
    bool IsImportFeatureEnabled,
    bool IsExportFeatureEnabled,
    bool CanImport,
    bool CanExport,
    IReadOnlySet<string> RestrictedFieldKeys,
    IReadOnlyList<string> RelatedMultiSheetEntityKeys,
    string? SchemaFingerprint = null
);

/// <summary>
/// Deterministic column-mapping suggestion produced during upload inspection.
/// </summary>
public sealed record DataExchangeSuggestedMappingDto(
    string SourceColumnHeader,
    string? TargetFieldKey,
    string Confidence,
    bool IsDiagnosticColumn,
    DataExchangeColumnType? TargetDataType
);

/// <summary>
/// Structured, localizable schema or preset compatibility warning emitted during upload inspection.
/// </summary>
/// <param name="Code">Stable machine-readable warning code (for example, <c>TEMPLATE_FINGERPRINT_DRIFT</c>).</param>
/// <param name="EntityKey">Entity key associated with the warning, when applicable.</param>
/// <param name="EntityDisplayNameEn">Localized English entity display name, when applicable.</param>
/// <param name="EntityDisplayNameAr">Localized Arabic entity display name, when applicable.</param>
/// <param name="PresetName">Saved mapping preset name associated with the warning, when applicable.</param>
/// <param name="SheetName">Worksheet name associated with the warning, when applicable.</param>
/// <param name="Items">Technical field keys or missing header names associated with the warning.</param>
public sealed record DataExchangeSchemaWarningDto(
    string Code,
    string? EntityKey = null,
    string? EntityDisplayNameEn = null,
    string? EntityDisplayNameAr = null,
    string? PresetName = null,
    string? SheetName = null,
    IReadOnlyList<string>? Items = null
);

/// <summary>
/// Inspected worksheet metadata, sample rows, and suggested column mappings.
/// </summary>
public sealed record DataExchangeInspectedSheetDto(
    string SheetName,
    string? SuggestedEntityKey,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyDictionary<string, string?>> SampleRows,
    int EstimatedRowCount,
    bool IsEmpty,
    IReadOnlyList<DataExchangeSuggestedMappingDto> SuggestedMappings,
    IReadOnlyList<DataExchangeSchemaWarningDto>? SchemaWarnings = null
);

/// <summary>
/// Staged upload inspection payload returned after OWASP file validation.
/// </summary>
public sealed record DataExchangeInspectResponseDto(
    Guid UploadId,
    string FileName,
    string Format,
    long ByteSize,
    string EntityKey,
    bool IsMultiSheet,
    IReadOnlyList<DataExchangeInspectedSheetDto> Sheets
);

/// <summary>
/// Per-worksheet entity, mode, and column mapping specification for multi-sheet imports.
/// </summary>
public sealed record DataExchangeSheetMappingInputDto(
    string SheetName,
    string EntityKey,
    DataExchangeImportMode Mode,
    IReadOnlyList<DataExchangeColumnMapping> Mappings
);

/// <summary>
/// Request payload for pre-flight dry-run validation and hard quota simulation.
/// </summary>
public sealed record DataExchangeDryRunRequestDto(
    Guid UploadId,
    string Format,
    string EntityKey,
    bool IsMultiSheet,
    DataExchangeImportMode Mode,
    DataExchangeIdentityOnboardingMode OnboardingMode,
    bool AllowCreateMissingLookups,
    string? TimeZoneId,
    IReadOnlyList<DataExchangeColumnMapping>? Mappings,
    IReadOnlyList<DataExchangeSheetMappingInputDto>? SheetMappings
);

/// <summary>
/// Per-worksheet validation and quota check summary produced during dry-run.
/// </summary>
public sealed record DataExchangeDryRunSheetSummaryDto(
    string SheetName,
    string EntityKey,
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    int EstimatedNewInserts,
    int EstimatedUpdates,
    int? QuotaMaxLimit,
    int? QuotaRemainingSlots,
    bool QuotaPassed,
    string? QuotaDenialReason
);

/// <summary>
/// Aggregate pre-flight dry-run result across all mapped worksheets.
/// </summary>
public sealed record DataExchangeDryRunResponseDto(
    Guid UploadId,
    bool CanExecute,
    bool ExecutedSyncEligible,
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    int EstimatedNewInserts,
    int EstimatedUpdates,
    bool QuotaPassed,
    string? QuotaDenialReason,
    IReadOnlyList<DataExchangeDryRunSheetSummaryDto> SheetSummaries,
    IReadOnlyList<DataExchangeRowValidationError> SampleErrors
);

/// <summary>
/// Request payload to execute a single-entity or multi-sheet import.
/// </summary>
public sealed record DataExchangeExecuteImportRequestDto(
    Guid UploadId,
    string Format,
    string OriginalFileName,
    string EntityKey,
    bool IsMultiSheet,
    DataExchangeImportMode Mode,
    DataExchangeIdentityOnboardingMode OnboardingMode,
    bool AllowCreateMissingLookups,
    string? TimeZoneId,
    IReadOnlyList<DataExchangeColumnMapping>? Mappings,
    IReadOnlyList<DataExchangeSheetMappingInputDto>? SheetMappings,
    bool RunInBackground = false
);

/// <summary>
/// Result of synchronous or queued import execution, with optional ephemeral one-time credentials.
/// </summary>
public sealed record DataExchangeExecuteImportResponseDto(
    Guid JobId,
    DataTransferJobStatus Status,
    bool ExecutedSynchronously,
    int TotalRows,
    int CommittedRows,
    int CreatedRows,
    int UpdatedRows,
    int RejectedRows,
    int CascadeDeferredRows,
    bool HasRejectedWorkbook,
    string? RejectedDownloadPath,
    string? ErrorSummary,
    [property: AstraSensitive]
        IReadOnlyList<DataExchangeGeneratedCredential>? EphemeralCredentials = null,
    int ProcessedRows = 0
);

/// <summary>
/// Request payload for streaming entity export.
/// </summary>
public sealed record DataExchangeExportRequestDto(
    string EntityKey,
    string Format = "xlsx",
    string Locale = "en",
    string? Search = null,
    IReadOnlyList<string>? SelectedColumns = null,
    IReadOnlyDictionary<string, string>? Filters = null
);

/// <summary>
/// Tenant-scoped saved column-mapping preset projection generated via AstraFlow compile-time mapping.
/// </summary>
public sealed class DataExchangeSavedPresetDto
{
    [AstraValueConverter(typeof(DataTransferMaps), nameof(DataTransferMaps.IdentityGuid))]
    public Guid Id { get; set; }

    public string EntityKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    [AstraValueConverter(typeof(DataTransferMaps), nameof(DataTransferMaps.IdentityImportMode))]
    public DataExchangeImportMode ImportMode { get; set; }

    [AstraValueConverter(typeof(DataTransferMaps), nameof(DataTransferMaps.IdentityMappings))]
    public IReadOnlyList<DataExchangeColumnMapping> Mappings { get; set; } = [];

    public bool IsDefault { get; set; }

    [AstraValueConverter(typeof(DataTransferMaps), nameof(DataTransferMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Request payload to create or update a saved column-mapping preset.
/// </summary>
public sealed record SaveMappingPresetRequestDto(
    Guid? Id,
    string EntityKey,
    string Name,
    DataExchangeImportMode ImportMode,
    IReadOnlyList<DataExchangeColumnMapping> Mappings,
    bool IsDefault = false
);

/// <summary>
/// Job history and execution telemetry projection for a <see cref="Domain.Entities.DataTransferJob"/>
/// generated via AstraFlow compile-time mapping.
/// </summary>
public sealed class DataTransferJobDto
{
    [AstraValueConverter(typeof(DataTransferMaps), nameof(DataTransferMaps.IdentityGuid))]
    public Guid Id { get; set; }

    [AstraValueConverter(typeof(DataTransferMaps), nameof(DataTransferMaps.IdentityJobKind))]
    public DataTransferJobKind Kind { get; set; }

    public string EntityKey { get; set; } = string.Empty;
    public bool IsMultiSheet { get; set; }
    public string ImportMode { get; set; } = string.Empty;
    public string OnboardingMode { get; set; } = string.Empty;
    public string FileFormat { get; set; } = string.Empty;
    public string? OriginalFileName { get; set; }

    [AstraValueConverter(typeof(DataTransferMaps), nameof(DataTransferMaps.IdentityJobStatus))]
    public DataTransferJobStatus Status { get; set; }

    public int TotalRows { get; set; }
    public int ProcessedRows { get; set; }
    public int ProgressPercent { get; set; }
    public int ValidRows { get; set; }
    public int CommittedRows { get; set; }
    public int CreatedRows { get; set; }
    public int UpdatedRows { get; set; }
    public int RejectedRows { get; set; }
    public string? ErrorSummary { get; set; }
    public bool HasRejectedWorkbook { get; set; }
    public bool HasExportWorkbook { get; set; }

    [AstraValueConverter(typeof(DataTransferMaps), nameof(DataTransferMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(DataTransferMaps),
        nameof(DataTransferMaps.IdentityNullableDateTime)
    )]
    public DateTime? StartedAtUtc { get; set; }

    [AstraValueConverter(
        typeof(DataTransferMaps),
        nameof(DataTransferMaps.IdentityNullableDateTime)
    )]
    public DateTime? CompletedAtUtc { get; set; }

    [AstraValueConverter(typeof(DataTransferMaps), nameof(DataTransferMaps.IdentityDateTime))]
    public DateTime ExpiresAtUtc { get; set; }
}

/// <summary>
/// In-memory generated workbook or delimited file payload.
/// </summary>
public sealed record DataExchangeBinaryFile(byte[] Bytes, string ContentType, string FileName);

/// <summary>
/// Streamed artifact download payload for rejected-row or exported workbooks.
/// </summary>
public sealed record DataExchangeStreamFile(
    [property: JsonIgnore] Stream Content,
    string ContentType,
    string FileName
);
