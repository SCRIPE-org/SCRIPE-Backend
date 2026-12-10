using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Enums;

namespace CRM.Domain.Entities;

/// <summary>
/// Explicit pipeline-level access control entry (ACL) authorizing a user or team principal
/// on a CRM pipeline (mandatory gate for <see cref="CrmPipelineAccessMode.Restricted"/> pipelines
/// and local pipeline management delegation).
/// </summary>
public class CrmPipelineAccess : AuditableEntity<Guid>, ITenantAwareEntity, IConcurrencyAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Target CRM pipeline identifier.
    /// </summary>
    public Guid PipelineId { get; set; }

    /// <summary>
    /// Principal kind ("User" or "Team").
    /// </summary>
    public string PrincipalKind { get; set; } = "User";

    /// <summary>
    /// User identifier (when PrincipalKind is "User") or OrganizationCore Team identifier (when "Team").
    /// </summary>
    public Guid PrincipalId { get; set; }

    /// <summary>
    /// Effective access level on this pipeline.
    /// </summary>
    public CrmPipelineAccessLevel AccessLevel { get; set; } = CrmPipelineAccessLevel.Viewer;

    /// <summary>
    /// Administrator or pipeline manager who granted this access entry.
    /// </summary>
    public Guid GrantedByUserId { get; set; }

    /// <summary>
    /// UTC timestamp when the ACL entry was granted.
    /// </summary>
    public DateTime GrantedAtUtc { get; set; }

    /// <summary>
    /// Optional UTC expiry timestamp for time-boxed pipeline access.
    /// </summary>
    public DateTime? ExpiresAtUtc { get; set; }

    /// <summary>
    /// Optional UTC revocation timestamp when access is withdrawn prior to expiry.
    /// </summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>
    /// Portable optimistic concurrency token across SQL Server, PostgreSQL, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Returns true if this pipeline ACL entry is active at the given UTC timestamp.
    /// </summary>
    public bool IsActiveAt(DateTime utcNow) =>
        !IsDeleted && RevokedAtUtc == null && (ExpiresAtUtc == null || ExpiresAtUtc > utcNow);
}
