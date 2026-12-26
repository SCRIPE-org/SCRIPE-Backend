using Core.Domain.Abstractions;
using DataTransfer.Domain.Enums;
using DataTransfer.Domain.Events;

namespace DataTransfer.Domain.Entities;

/// <summary>
/// Durable aggregate root and job ledger for synchronous and asynchronous SCRIPE Data Exchange Studio transfers,
/// holding staging/rejected/export blob pointers (24h TTL), quota lease references, actor snapshots,
/// and transactional outbox domain events.
/// </summary>
public class DataTransferJob : AggregateRoot<Guid>, ITenantAwareEntity, IConcurrencyAwareEntity
{
    private Guid? _tenantId;

    /// <summary>Gets or initializes the tenant identifier owning this transfer job.</summary>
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

    /// <summary>Gets or sets the job execution kind (Import, Export, or MultiSheetMigration).</summary>
    public DataTransferJobKind Kind { get; set; } = DataTransferJobKind.Import;

    /// <summary>Gets or sets the primary entity key targeted by this transfer job.</summary>
    public string EntityKey { get; set; } = null!;

    /// <summary>Gets or sets a value indicating whether the job executes a multi-sheet migration workbook.</summary>
    public bool IsMultiSheet { get; set; }

    /// <summary>Gets or sets the requested import write mode (for example Upsert or Insert).</summary>
    public string ImportMode { get; set; } = "Upsert";

    /// <summary>Gets or sets the identity onboarding mode applied during user imports.</summary>
    public string OnboardingMode { get; set; } = "StagedPendingInvite";

    /// <summary>Gets or sets a value indicating whether missing lookup values may be auto-created during import.</summary>
    public bool AllowCreateMissingLookups { get; set; }

    /// <summary>Gets or sets the normalized spreadsheet format extension (xlsx, csv, or tsv).</summary>
    public string FileFormat { get; set; } = "xlsx";

    /// <summary>Gets or sets the original uploaded filename, if available.</summary>
    public string? OriginalFileName { get; set; }

    /// <summary>Gets or sets the current lifecycle status of the transfer job.</summary>
    public DataTransferJobStatus Status { get; set; } = DataTransferJobStatus.Queued;

    /// <summary>Gets or sets the total number of data rows observed for this job.</summary>
    public int TotalRows { get; set; }

    /// <summary>Gets or sets the number of data rows evaluated so far.</summary>
    public int ProcessedRows { get; set; }

    /// <summary>Gets or sets the count of rows that passed dry-run validation.</summary>
    public int ValidRows { get; set; }

    /// <summary>Gets or sets the count of rows committed into target module stores.</summary>
    public int CommittedRows { get; set; }

    /// <summary>Gets or sets the count of newly created records.</summary>
    public int CreatedRows { get; set; }

    /// <summary>Gets or sets the count of updated existing records.</summary>
    public int UpdatedRows { get; set; }

    /// <summary>Gets or sets the count of rows rejected with validation or persistence errors.</summary>
    public int RejectedRows { get; set; }

    /// <summary>Gets or sets the quota resource key reserved for net-new entity creation.</summary>
    public string? QuotaResourceType { get; set; }

    /// <summary>Gets or sets the active quota reservation lease identifier, if any.</summary>
    public Guid? QuotaLeaseId { get; set; }

    /// <summary>Gets or sets the number of quota slots reserved ahead of execution.</summary>
    public int ReservedQuotaSlots { get; set; }

    /// <summary>Gets or sets the blob key for the uploaded source workbook.</summary>
    public string? SourceBlobKey { get; set; }

    /// <summary>Gets or sets the blob key for the generated rejected-rows workbook.</summary>
    public string? RejectedBlobKey { get; set; }

    /// <summary>Gets or sets the blob key for the generated export workbook or CSV.</summary>
    public string? ExportBlobKey { get; set; }

    /// <summary>Gets or sets the serialized actor/tenant snapshot used for background execution.</summary>
    [AuditRedacted]
    public string? ActorSnapshotJson { get; set; }

    /// <summary>Gets or sets the serialized single-entity mapping or export request payload.</summary>
    public string? MappingJson { get; set; }

    /// <summary>Gets or sets the serialized multi-sheet mapping configuration.</summary>
    public string? SheetMappingsJson { get; set; }

    /// <summary>Gets or sets the terminal summary or error description for the job.</summary>
    public string? ErrorSummary { get; set; }

    /// <summary>Gets or sets the IANA or Windows timezone identifier applied when parsing dates.</summary>
    public string? TimeZoneId { get; set; }

    /// <summary>Gets or sets the UTC expiration timestamp after which staged artifacts are purged.</summary>
    public DateTime ExpiresAtUtc { get; set; } = DateTime.UtcNow.AddHours(24);

    /// <summary>Gets or sets the UTC timestamp when execution began.</summary>
    public DateTime? StartedAtUtc { get; set; }

    /// <summary>Gets or sets the UTC timestamp when execution finished.</summary>
    public DateTime? CompletedAtUtc { get; set; }

    /// <summary>Gets or sets the optimistic concurrency token for job ledger updates.</summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    /// <summary>Advances the optimistic concurrency token prior to persistence.</summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Raises a <see cref="DataExchangeJobCompletedEvent"/> once for this job's terminal state so
    /// <c>BaseDbContext</c> captures it atomically into <c>datatransfer.outbox_messages</c> on save.
    /// </summary>
    public void RaiseCompletedEvent()
    {
        if (DomainEvents.OfType<DataExchangeJobCompletedEvent>().Any())
        {
            return;
        }

        AddDomainEvent(
            new DataExchangeJobCompletedEvent(
                Id,
                TenantId,
                Kind,
                EntityKey,
                IsMultiSheet,
                Status,
                TotalRows,
                CommittedRows,
                CreatedRows,
                UpdatedRows,
                RejectedRows,
                CompletedAtUtc ?? DateTime.UtcNow
            )
        );
    }
}
