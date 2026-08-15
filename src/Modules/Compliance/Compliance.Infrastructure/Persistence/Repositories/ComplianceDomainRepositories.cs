using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.Persistence;
using Core.Domain.Abstractions;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Core.Application.Common;

namespace Compliance.Infrastructure.Persistence.Repositories;


// ─────────────────────────────────────────────────────────────────────────────
//  RegulationProfileRepository
// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Defines utility methods and parameters for the Regulation Profile Repository component within the identity, billing, or system layers.
/// </summary>
public class RegulationProfileRepository(ComplianceDbContext context)
    : Repository<RegulationProfile, Guid>(context), IRegulationProfileRepository
{
    public async Task<RegulationProfile?> GetByCodeAsync(string code, CancellationToken ct = default)
        => await AsNoTracking().FirstOrDefaultAsync(r => r.Code == code, ct);
    public async Task<List<RegulationProfile>> GetAllActiveAsync(CancellationToken ct = default)
        => await AsNoTracking().Where(r => r.IsActive).OrderBy(r => r.Name).ToListAsync(ct);
}
// ─────────────────────────────────────────────────────────────────────────────
//  ConsentPurposeRepository
// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Defines utility methods and parameters for the Consent Purpose Repository component within the identity, billing, or system layers.
/// </summary>
public class ConsentPurposeRepository(ComplianceDbContext context)
    : Repository<ConsentPurpose, Guid>(context), IConsentPurposeRepository
{
    public async Task<List<ConsentPurpose>> GetByRegulationAsync(Guid regulationProfileId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(p => p.RegulationProfileId == regulationProfileId && p.IsActive)
            .OrderBy(p => p.Key)
            .ToListAsync(ct);
    public async Task<ConsentPurpose?> GetByKeyAsync(string key, Guid regulationProfileId, CancellationToken ct = default)
        => await AsNoTracking()
            .FirstOrDefaultAsync(p => p.Key == key && p.RegulationProfileId == regulationProfileId, ct);
}
// ─────────────────────────────────────────────────────────────────────────────
//  ConsentRecordRepository
// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Defines utility methods and parameters for the Consent Record Repository component within the identity, billing, or system layers.
/// </summary>
public class ConsentRecordRepository(ComplianceDbContext context)
    : Repository<ConsentRecord, Guid>(context), IConsentRecordRepository
{
    public async Task BulkInsertAsync(IEnumerable<ConsentRecord> records, CancellationToken ct = default)
    {
        await context.Set<ConsentRecord>().AddRangeAsync(records, ct);
    }
    public async Task<List<ConsentRecord>> GetHistoryAsync(Guid subjectId, SubjectType subjectType, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(r => r.SubjectId == subjectId && r.SubjectType == subjectType)
            .OrderByDescending(r => r.RecordedAt)
            .ToListAsync(ct);
}
// ─────────────────────────────────────────────────────────────────────────────
//  ConsentSnapshotRepository
// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Defines utility methods and parameters for the Consent Snapshot Repository component within the identity, billing, or system layers.
/// </summary>
public class ConsentSnapshotRepository(ComplianceDbContext context)
    : Repository<ConsentSnapshot, Guid>(context), IConsentSnapshotRepository
{
    public async Task<List<ConsentSnapshot>> GetBySubjectAsync(Guid subjectId, SubjectType subjectType, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(s => s.SubjectId == subjectId && s.SubjectType == subjectType)
            .ToListAsync(ct);
    public async Task UpsertAsync(ConsentSnapshot snapshot, CancellationToken ct = default)
    {
        // ConsentSnapshot is keyed by SubjectId × PurposeId — one row per subject/purpose pair
        var existing = await context.Set<ConsentSnapshot>()
            .FirstOrDefaultAsync(s => s.SubjectId == snapshot.SubjectId
                                   && s.PurposeId == snapshot.PurposeId
                                   && s.TenantId == snapshot.TenantId, ct);
        if (existing is null)
            await context.Set<ConsentSnapshot>().AddAsync(snapshot, ct);
        else
        {
            existing.CurrentAction = snapshot.CurrentAction;
            existing.ConsentVersion = snapshot.ConsentVersion;
            existing.RequiresReConsent = snapshot.RequiresReConsent;
            existing.LastUpdatedAt = snapshot.LastUpdatedAt;
        }
    }
    public async Task<Dictionary<string, int>> GetOptInRatesAsync(Guid tenantId, CancellationToken ct = default)
    {
        // Returns purposeId → opt-in-count for the tenant (Granted = opted in)
        var snapshots = await AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.CurrentAction == ConsentAction.Granted)
            .Select(s => s.PurposeId.ToString())
            .ToListAsync(ct);
        var result = new Dictionary<string, int>();
        foreach (var key in snapshots)
            result[key] = result.TryGetValue(key, out var c) ? c + 1 : 1;
        return result;
    }
    public async Task<List<Guid>> GetSubjectsRequiringReConsentAsync(Guid tenantId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.RequiresReConsent)
            .Select(s => s.SubjectId)
            .Distinct()
            .ToListAsync(ct);
    /// <inheritdoc/>
    /// IgnoreQueryFilters: backs ConsentExpiryJob, which runs with no HttpContext. The tenant
    /// global filter would otherwise only match TenantId == null snapshots — silently skipping
    /// re-consent flagging for every real tenant.
    public async Task<List<ConsentSnapshot>> GetSnapshotsWithStaleVersionAsync(
        Guid purposeId,
        string currentVersion,
        CancellationToken ct = default)
        // Track these for write — ConsentExpiryJob will call Update() then SaveChanges()
        => await context.Set<ConsentSnapshot>()
            .IgnoreQueryFilters()
            .Where(s => s.PurposeId == purposeId
                     && s.CurrentAction == ConsentAction.Granted
                     && s.ConsentVersion != currentVersion
                     && !s.RequiresReConsent)        // skip already-flagged
            .ToListAsync(ct);
}
// ─────────────────────────────────────────────────────────────────────────────
//  DataSubjectRequestRepository
// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Defines utility methods and parameters for the Data Subject Request Repository component within the identity, billing, or system layers.
/// </summary>
public class DataSubjectRequestRepository(ComplianceDbContext context)
    : Repository<DataSubjectRequest, Guid>(context), IDataSubjectRequestRepository
{
    // IgnoreQueryFilters on GetApprovedForExecutionAsync, GetApproachingDeadlineAsync,
    // GetExpiredExportsAsync, and GetWithHistoryForUpdateAsync: these back DSR background jobs
    // (DsrExecutionJob, DsrEscalationJob, DsrExportCleanupJob) that run with no HttpContext, so
    // ComplianceDbContext's tenant global filter would otherwise only match TenantId == null
    // rows — silently skipping every real tenant's DSR execution/escalation/export cleanup.
    // GetWithHistoryAsync is excluded: it's an HTTP-request-path read, correctly tenant-scoped.
    public async Task<List<DataSubjectRequest>> GetApprovedForExecutionAsync(int batchSize, CancellationToken ct = default)
        => await context.Set<DataSubjectRequest>()
            .IgnoreQueryFilters()
            .Include(d => d.StatusHistory)
            .Where(d => d.Status == DsrStatus.Approved && !d.IsDeleted)
            .OrderBy(d => d.CreatedAt)
            .Take(batchSize)
            .ToListAsync(ct);
    public async Task<List<DataSubjectRequest>> GetApproachingDeadlineAsync(CancellationToken ct = default)
        => await AsNoTrackingIgnoreFilters()
            .Include(d => d.StatusHistory)           // needed for SLA escalation idempotency check
            .Where(d => (d.Status == DsrStatus.Pending || d.Status == DsrStatus.InReview) && !d.IsDeleted)
            .Where(d => d.Deadline > DateTime.UtcNow)
            .OrderBy(d => d.Deadline)
            .ToListAsync(ct);
    public async Task<List<DataSubjectRequest>> GetExpiredExportsAsync(DateTime threshold, CancellationToken ct = default)
        => await context.Set<DataSubjectRequest>()
            .IgnoreQueryFilters()
            .Where(d => d.ExportFileUrl != null && d.CompletedAt.HasValue && d.CompletedAt.Value < threshold)
            .ToListAsync(ct);
    public async Task<DataSubjectRequest?> GetWithHistoryAsync(Guid id, CancellationToken ct = default)
        => await AsNoTracking()
            .Include(d => d.StatusHistory.OrderByDescending(h => h.OccurredAt))
            .FirstOrDefaultAsync(d => d.Id == id, ct);
    /// <summary>
    /// Tracked variant — use ONLY for write operations to prevent DbUpdateConcurrencyException.
    /// EF change tracking is active; do NOT call dsrRepo.Update() after mutating — SaveChangesAsync detects changes automatically.
    /// </summary>
    public async Task<DataSubjectRequest?> GetWithHistoryForUpdateAsync(Guid id, CancellationToken ct = default)
        => await context.Set<DataSubjectRequest>()
            .IgnoreQueryFilters()
            .Include(d => d.StatusHistory.OrderByDescending(h => h.OccurredAt))
            .FirstOrDefaultAsync(d => d.Id == id, ct);
}
// ─────────────────────────────────────────────────────────────────────────────
//  DsrModuleExecutionRepository
// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Defines utility methods and parameters for the Dsr Module Execution Repository component within the identity, billing, or system layers.
/// </summary>
public class DsrModuleExecutionRepository(ComplianceDbContext context)
    : Repository<DsrModuleExecution, Guid>(context), IDsrModuleExecutionRepository
{
    public async Task<List<DsrModuleExecution>> GetByDsrAsync(Guid dsrId, CancellationToken ct = default)
        => await context.Set<DsrModuleExecution>()
            .Where(e => e.DataSubjectRequestId == dsrId)
            .ToListAsync(ct);
    public async Task<List<DsrModuleExecution>> GetFailedForRetryAsync(Guid dsrId, CancellationToken ct = default)
        => await context.Set<DsrModuleExecution>()
            .Where(e => e.DataSubjectRequestId == dsrId && !e.IsCompleted && e.RetryCount < 3)
            .ToListAsync(ct);
}
// ─────────────────────────────────────────────────────────────────────────────
//  RetentionPolicyRepository
// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Defines utility methods and parameters for the Retention Policy Repository component within the identity, billing, or system layers.
/// </summary>
public class RetentionPolicyRepository(ComplianceDbContext context)
    : Repository<RetentionPolicy, Guid>(context), IRetentionPolicyRepository
{
    // IgnoreQueryFilters: backs RetentionEnforcementJob, which runs with no HttpContext.
    // ComplianceDbContext's tenant global filter would otherwise only match TenantId == null
    // policies — silently skipping retention enforcement for every real tenant.
    // TenantId != null: system templates have no concrete tenant to enforce against, so
    // they're excluded from enforcement even though they're visible/queryable as templates.
    public async Task<List<RetentionPolicy>> GetDueForEvaluationAsync(int batchSize, CancellationToken ct = default)
        => await AsNoTrackingIgnoreFilters()
            .Where(p => p.TenantId != null && p.IsActive && !p.IsDeleted && p.NextEvaluationAt <= DateTime.UtcNow)
            .OrderBy(p => p.NextEvaluationAt)
            .Take(batchSize)
            .ToListAsync(ct);
    // Includes global system templates (TenantId == null) alongside the tenant's own policies.
    public async Task<List<RetentionPolicy>> GetByTenantAsync(Guid tenantId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(p => (p.TenantId == null || p.TenantId == tenantId) && !p.IsDeleted)
            .OrderBy(p => p.Category)
            .ToListAsync(ct);
}
// ─────────────────────────────────────────────────────────────────────────────
//  RetentionExecutionRepository
// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Defines utility methods and parameters for the Retention Execution Repository component within the identity, billing, or system layers.
/// </summary>
public class RetentionExecutionRepository(ComplianceDbContext context)
    : Repository<RetentionExecution, Guid>(context), IRetentionExecutionRepository
{
    public async Task<List<RetentionExecution>> GetByPolicyAsync(Guid policyId, int page, int pageSize, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(e => e.RetentionPolicyId == policyId)
            .OrderByDescending(e => e.StartedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
}
// ─────────────────────────────────────────────────────────────────────────────
//  DataInventoryRepository
// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Defines utility methods and parameters for the Data Inventory Repository component within the identity, billing, or system layers.
/// </summary>
public class DataInventoryRepository(ComplianceDbContext context)
    : Repository<DataInventoryItem, Guid>(context), IDataInventoryRepository
{
    public async Task<List<DataInventoryItem>> GetByModuleAsync(string moduleName, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(i => i.ModuleName == moduleName)
            .OrderBy(i => i.EntityName)
            .ToListAsync(ct);
    /// <summary>
    /// Server-side paginated query via specification predicate — avoids loading all rows.
    /// Returns (items, totalCount) for proper paginated responses.
    /// </summary>
    public async Task<(IReadOnlyList<DataInventoryItem> Items, int Total)> ListPagedAsync(
        ISpecification<DataInventoryItem> spec,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = AsNoTracking().Where(spec.ToExpression());
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(i => i.ModuleName)
            .ThenBy(i => i.EntityName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, total);
    }
    public async Task BulkUpsertAsync(IEnumerable<DataInventoryItem> items, CancellationToken ct = default)
    {
        foreach (var item in items)
        {
            // Match by TenantId + ModuleName + EntityName + FieldName (tenant-aware GDPR Art. 30 key)
            var existing = await context.Set<DataInventoryItem>()
                .FirstOrDefaultAsync(i =>
                    i.TenantId == item.TenantId &&
                    i.ModuleName == item.ModuleName &&
                    i.EntityName == item.EntityName &&
                    i.FieldName == item.FieldName, ct);
            if (existing is null)
                await context.Set<DataInventoryItem>().AddAsync(item, ct);
            else
            {
                existing.Description = item.Description;
                existing.DataCategory = item.DataCategory;
                existing.IsAnonymizedOnErasure = item.IsAnonymizedOnErasure;
                existing.IsIncludedInExport = item.IsIncludedInExport;
                existing.LegalBasis = item.LegalBasis;
                existing.IsActive = item.IsActive;
            }
        }
    }
}
// ─────────────────────────────────────────────────────────────────────────────
//  ComplianceReportRepository
// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Defines utility methods and parameters for the Compliance Report Repository component within the identity, billing, or system layers.
/// </summary>
public class ComplianceReportRepository(ComplianceDbContext context)
    : Repository<ComplianceReport, Guid>(context), IComplianceReportRepository
{
    public async Task<List<ComplianceReport>> GetExpiredAsync(DateTime threshold, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(r => r.GeneratedAt.HasValue && r.GeneratedAt.Value < threshold && r.IsReady)
            .ToListAsync(ct);
    public async Task<List<ComplianceReport>> GetPendingReportsAsync(CancellationToken ct = default)
        => await context.Set<ComplianceReport>()
            .Where(r => !r.IsReady && !r.IsDeleted)
            .OrderBy(r => r.CreatedAt)
            .Take(50)
            .ToListAsync(ct);
}