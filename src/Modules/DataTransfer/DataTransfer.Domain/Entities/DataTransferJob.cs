using Core.Domain.Abstractions;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Domain.Entities;

/// <summary>
/// Durable job ledger for synchronous and asynchronous SCRIPE Data Exchange Studio transfers,
/// holding staging/rejected/export blob pointers (24h TTL), quota lease references, and actor snapshots.
/// </summary>
public class DataTransferJob : AuditableEntity<Guid>, ITenantAwareEntity
{
    private Guid? _tenantId;

    public Guid? TenantId
    {
        get => _tenantId;
        init => _tenantId = value;
    }

    Guid? ITenantAwareEntity.TenantId
    {
        get => TenantId;
        set
        {
            if (!_tenantId.HasValue)
                _tenantId = value;
        }
    }

    public DataTransferJobKind Kind { get; set; } = DataTransferJobKind.Import;
    public string EntityKey { get; set; } = null!;
    public bool IsMultiSheet { get; set; }
    public string ImportMode { get; set; } = "Upsert";
    public string OnboardingMode { get; set; } = "StagedPendingInvite";
    public bool AllowCreateMissingLookups { get; set; }
    public string FileFormat { get; set; } = "xlsx";
    public string? OriginalFileName { get; set; }
    public DataTransferJobStatus Status { get; set; } = DataTransferJobStatus.Queued;

    public int TotalRows { get; set; }
    public int ProcessedRows { get; set; }
    public int ValidRows { get; set; }
    public int CommittedRows { get; set; }
    public int CreatedRows { get; set; }
    public int UpdatedRows { get; set; }
    public int RejectedRows { get; set; }

    public string? QuotaResourceType { get; set; }
    public Guid? QuotaLeaseId { get; set; }
    public int ReservedQuotaSlots { get; set; }

    public string? SourceBlobKey { get; set; }
    public string? RejectedBlobKey { get; set; }
    public string? ExportBlobKey { get; set; }

    public string? ActorSnapshotJson { get; set; }
    public string? MappingJson { get; set; }
    public string? SheetMappingsJson { get; set; }
    public string? ErrorSummary { get; set; }
    public string? TimeZoneId { get; set; }

    public DateTime ExpiresAtUtc { get; set; } = DateTime.UtcNow.AddHours(24);
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }

    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();
}
