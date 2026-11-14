using Core.Application.DataExchange;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Application.Mapping;

/// <summary>
/// Flat Data Transfer Job model structured for zero-allocation compile-time mapping
/// via AstraFlow <c>[AstraGenerateMapping]</c>. Inherits directly from <see cref="object"/> per AFM001 invariants.
/// </summary>
public sealed class DataTransferJobModel
{
    public Guid Id { get; set; }
    public DataTransferJobKind Kind { get; set; }
    public string EntityKey { get; set; } = string.Empty;
    public bool IsMultiSheet { get; set; }
    public string ImportMode { get; set; } = string.Empty;
    public string OnboardingMode { get; set; } = string.Empty;
    public string FileFormat { get; set; } = string.Empty;
    public string? OriginalFileName { get; set; }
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
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}

/// <summary>
/// Flat Saved Mapping Preset model structured for zero-allocation compile-time mapping
/// via AstraFlow <c>[AstraGenerateMapping]</c>. Inherits directly from <see cref="object"/> per AFM001 invariants.
/// </summary>
public sealed class DataExchangeSavedPresetModel
{
    public Guid Id { get; set; }
    public string EntityKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DataExchangeImportMode ImportMode { get; set; }
    public IReadOnlyList<DataExchangeColumnMapping> Mappings { get; set; } = [];
    public bool IsDefault { get; set; }
    public DateTime CreatedAt { get; set; }
}
