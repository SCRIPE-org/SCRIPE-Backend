using System.Linq.Expressions;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Core.Domain.Abstractions;

namespace Compliance.Domain.Specifications;

// ── DSR Specifications ─────────────────────────────────────────────────────────

/// <summary>
/// Filters DSRs by optional tenant scope, status, request type, and subject email search.
/// SuperAdmin queries pass null TenantId to see all tenants.
/// </summary>
public sealed class DsrSearchSpec : Specification<DataSubjectRequest>
{
    private readonly Guid? _tenantId;
    private readonly DsrStatus? _status;
    private readonly DsrRequestType? _requestType;
    private readonly string? _search;

    public DsrSearchSpec(
        Guid? tenantId,
        DsrStatus? status,
        DsrRequestType? requestType,
        string? search
    )
    {
        _tenantId = tenantId;
        _status = status;
        _requestType = requestType;
        _search = search?.ToLowerInvariant();
    }

    public override Expression<Func<DataSubjectRequest, bool>> ToExpression() =>
        dsr =>
            (_tenantId == null || dsr.TenantId == _tenantId)
            && (_status == null || dsr.Status == _status)
            && (_requestType == null || dsr.RequestType == _requestType)
            && (
                _search == null
                || dsr.SubjectEmail.Contains(_search, StringComparison.OrdinalIgnoreCase)
            );
}

/// <summary>
/// Selects DSRs that are approaching their SLA deadline (within the next N hours).
/// </summary>
public sealed class DsrApproachingDeadlineSpec : Specification<DataSubjectRequest>
{
    private readonly int _warningHours;

    public DsrApproachingDeadlineSpec(int warningHours = 48) => _warningHours = warningHours;

    public override Expression<Func<DataSubjectRequest, bool>> ToExpression() =>
        dsr =>
            !dsr.IsDeleted
            && (dsr.Status == DsrStatus.Pending || dsr.Status == DsrStatus.InReview)
            && dsr.Deadline > DateTime.UtcNow
            && dsr.Deadline <= DateTime.UtcNow.AddHours(_warningHours);
}

// ── Retention Policy Specifications ───────────────────────────────────────────

/// <summary>
/// Selects active retention policies due for evaluation right now.
/// </summary>
public sealed class RetentionDueForEvaluationSpec : Specification<RetentionPolicy>
{
    public override Expression<Func<RetentionPolicy, bool>> ToExpression() =>
        p => p.IsActive && !p.IsDeleted && p.NextEvaluationAt <= DateTime.UtcNow;
}

// ── Consent Specifications ─────────────────────────────────────────────────────

/// <summary>
/// Filters consent snapshots for a specific tenant that require re-consent.
/// </summary>
public sealed class ConsentRequiresReConsentSpec : Specification<ConsentSnapshot>
{
    private readonly Guid _tenantId;

    public ConsentRequiresReConsentSpec(Guid tenantId) => _tenantId = tenantId;

    public override Expression<Func<ConsentSnapshot, bool>> ToExpression() =>
        s => s.TenantId == _tenantId && s.RequiresReConsent;
}

/// <summary>
/// Filters consent records for a specific subject across all purposes.
/// </summary>
public sealed class ConsentHistorySpec : Specification<ConsentRecord>
{
    private readonly Guid _subjectId;
    private readonly SubjectType _subjectType;

    public ConsentHistorySpec(Guid subjectId, SubjectType subjectType)
    {
        _subjectId = subjectId;
        _subjectType = subjectType;
    }

    public override Expression<Func<ConsentRecord, bool>> ToExpression() =>
        r => r.SubjectId == _subjectId && r.SubjectType == _subjectType;
}

// ── Compliance Report Specifications ──────────────────────────────────────────

/// <summary>
/// Selects compliance reports for a given tenant, ordered by newest first.
/// </summary>
public sealed class TenantReportsSpec : Specification<ComplianceReport>
{
    private readonly Guid _tenantId;

    public TenantReportsSpec(Guid tenantId) => _tenantId = tenantId;

    public override Expression<Func<ComplianceReport, bool>> ToExpression() =>
        r => r.TenantId == _tenantId && !r.IsDeleted;
}

/// <summary>
/// Selects compliance reports that are pending generation (not yet ready).
/// </summary>
public sealed class PendingReportsSpec : Specification<ComplianceReport>
{
    public override Expression<Func<ComplianceReport, bool>> ToExpression() =>
        r => !r.IsReady && !r.IsDeleted;
}

// ── Data Inventory Specifications ─────────────────────────────────────────────

/// <summary>
/// Searches data inventory items by module name, entity name, or field name within a tenant.
/// </summary>
public sealed class DataInventorySearchSpec : Specification<DataInventoryItem>
{
    private readonly Guid? _tenantId;
    private readonly string? _search;

    /// <param name="tenantId">
    /// Tenant scope. Pass null for SuperAdmin (sees all items across all tenants).
    /// Non-null returns tenant-specific items + platform-global items (TenantId = null).
    /// </param>
    public DataInventorySearchSpec(Guid? tenantId, string? search)
    {
        _tenantId = tenantId;
        _search = search?.ToLowerInvariant();
    }

    public override Expression<Func<DataInventoryItem, bool>> ToExpression() =>
        i =>
            // SuperAdmin (tenantId = null) → see everything
            // Tenant admin → see own items + platform-global (null TenantId) items
            (_tenantId == null || i.TenantId == null || i.TenantId == _tenantId)
            && (
                _search == null
                || i.ModuleName.Contains(_search, StringComparison.OrdinalIgnoreCase)
                || i.EntityName.Contains(_search, StringComparison.OrdinalIgnoreCase)
                || i.FieldName.Contains(_search, StringComparison.OrdinalIgnoreCase)
            );
}
