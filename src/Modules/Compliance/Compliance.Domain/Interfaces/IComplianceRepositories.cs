using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Core.Domain.Abstractions;

namespace Compliance.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling regulation profile repository actions.
/// </summary>
public interface IRegulationProfileRepository : IRepository<RegulationProfile, Guid>
{
    Task<RegulationProfile?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<List<RegulationProfile>> GetAllActiveAsync(CancellationToken ct = default);
}

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling consent purpose repository actions.
/// </summary>
public interface IConsentPurposeRepository : IRepository<ConsentPurpose, Guid>
{
    Task<List<ConsentPurpose>> GetByRegulationAsync(
        Guid regulationProfileId,
        CancellationToken ct = default
    );
    Task<ConsentPurpose?> GetByKeyAsync(
        string key,
        Guid regulationProfileId,
        CancellationToken ct = default
    );
}

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling consent record repository actions.
/// </summary>
public interface IConsentRecordRepository : IRepository<ConsentRecord, Guid>
{
    Task BulkInsertAsync(IEnumerable<ConsentRecord> records, CancellationToken ct = default);
    Task<List<ConsentRecord>> GetHistoryAsync(
        Guid subjectId,
        SubjectType subjectType,
        CancellationToken ct = default
    );
}

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling consent snapshot repository actions.
/// </summary>
public interface IConsentSnapshotRepository : IRepository<ConsentSnapshot, Guid>
{
    Task<List<ConsentSnapshot>> GetBySubjectAsync(
        Guid subjectId,
        SubjectType subjectType,
        CancellationToken ct = default
    );
    Task UpsertAsync(ConsentSnapshot snapshot, CancellationToken ct = default);
    Task<Dictionary<string, int>> GetOptInRatesAsync(Guid tenantId, CancellationToken ct = default);
    Task<List<Guid>> GetSubjectsRequiringReConsentAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns all active (Granted) snapshots for <paramref name="purposeId"/>
    /// whose ConsentVersion does not match <paramref name="currentVersion"/>.
    /// Used by ConsentExpiryJob to detect stale consents after policy text changes.
    /// GDPR Art. 7 compliance hook.
    /// </summary>
    Task<List<ConsentSnapshot>> GetSnapshotsWithStaleVersionAsync(
        Guid purposeId,
        string currentVersion,
        CancellationToken ct = default
    );
}

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling data subject request repository actions.
/// </summary>
public interface IDataSubjectRequestRepository : IRepository<DataSubjectRequest, Guid>
{
    Task<List<DataSubjectRequest>> GetApprovedForExecutionAsync(
        int batchSize,
        CancellationToken ct = default
    );
    Task<List<DataSubjectRequest>> GetApproachingDeadlineAsync(CancellationToken ct = default);
    Task<List<DataSubjectRequest>> GetExpiredExportsAsync(
        DateTime threshold,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns DSR with StatusHistory using AsNoTracking — for read-only queries only.
    /// </summary>
    Task<DataSubjectRequest?> GetWithHistoryAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Returns DSR with StatusHistory using EF change tracking — use ONLY for write operations
    /// (ReviewDsr, CancelDsr, ConfirmErasure). This prevents DbUpdateConcurrencyException.
    /// </summary>
    Task<DataSubjectRequest?> GetWithHistoryForUpdateAsync(Guid id, CancellationToken ct = default);
}

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling dsr module execution repository actions.
/// </summary>
public interface IDsrModuleExecutionRepository : IRepository<DsrModuleExecution, Guid>
{
    Task<List<DsrModuleExecution>> GetByDsrAsync(Guid dsrId, CancellationToken ct = default);
    Task<List<DsrModuleExecution>> GetFailedForRetryAsync(
        Guid dsrId,
        CancellationToken ct = default
    );
}

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling retention policy repository actions.
/// </summary>
public interface IRetentionPolicyRepository : IRepository<RetentionPolicy, Guid>
{
    Task<List<RetentionPolicy>> GetDueForEvaluationAsync(
        int batchSize,
        CancellationToken ct = default
    );
    Task<List<RetentionPolicy>> GetByTenantAsync(Guid tenantId, CancellationToken ct = default);
}

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling retention execution repository actions.
/// </summary>
public interface IRetentionExecutionRepository : IRepository<RetentionExecution, Guid>
{
    Task<List<RetentionExecution>> GetByPolicyAsync(
        Guid policyId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );
}

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling data inventory repository actions.
/// </summary>
public interface IDataInventoryRepository : IRepository<DataInventoryItem, Guid>
{
    Task<List<DataInventoryItem>> GetByModuleAsync(
        string moduleName,
        CancellationToken ct = default
    );
    Task BulkUpsertAsync(IEnumerable<DataInventoryItem> items, CancellationToken ct = default);

    /// <summary>
    /// Returns a paged result with server-side filtering via specification.
    /// Returns (items, totalCount) tuple for GDPR Art. 30 RoPA paginated views.
    /// </summary>
    Task<(IReadOnlyList<DataInventoryItem> Items, int Total)> ListPagedAsync(
        ISpecification<DataInventoryItem> spec,
        int page,
        int pageSize,
        CancellationToken ct = default
    );
}

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling compliance report repository actions.
/// </summary>
public interface IComplianceReportRepository : IRepository<ComplianceReport, Guid>
{
    Task<List<ComplianceReport>> GetExpiredAsync(
        DateTime threshold,
        CancellationToken ct = default
    );
    Task<List<ComplianceReport>> GetPendingReportsAsync(CancellationToken ct = default);
}
