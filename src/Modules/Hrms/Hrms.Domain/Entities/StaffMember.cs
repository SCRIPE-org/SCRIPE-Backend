using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Staff business profile. Owned by HRMS, tenant-scoped. Links to an Identity
/// actor by stable ID only (no cross-module FK/navigation).
/// </summary>
/// <remarks>
/// Extends <c>AggregateRoot&lt;Guid&gt;</c> so it can raise <c>EntityDeletedEvent</c> on delete — see
/// <see cref="RaiseDeletedEvent"/>. <c>AggregateRoot</c> derives from <c>AuditableEntity</c>, so this
/// adds a domain-event list and takes nothing away; the only accompanying requirement is
/// <c>builder.Ignore(e =&gt; e.DomainEvents)</c> in the EF configuration.
/// </remarks>
/// <summary>
/// Represents the StaffMember type.
/// </summary>
public class StaffMember : AggregateRoot<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Optional stable link to an Identity User or CustomerAccount aggregate; null until access is
    /// needed. Identity is a different module, so this is a plain Guid reference only --
    /// never an EF navigation/FK (rule 9). Validated tenant-scoped via IUserReader/
    /// ICustomerAccountReader before persistence (F-18 fold-in; see Contacts's LinkedUserId/
    /// LinkedCustomerAccountId under F-18b for the identical pattern).
    /// </summary>
    public Guid? IdentityUserId { get; set; }

    /// <summary>
    /// Exact full legal name as entered by user, preserving multi-part Arabic/patronymic names without lossy splits.
    /// </summary>
    [AuditRedacted]
    public string? FullName { get; set; }

    [AuditRedacted]
    public string FirstName { get; set; } = string.Empty;

    [AuditRedacted]
    public string LastName { get; set; } = string.Empty;

    [AuditRedacted]
    public string? Email { get; set; }

    [AuditRedacted]
    public string? Phone { get; set; }
    public string? JobTitle { get; set; }
    public new bool IsActive { get; set; } = true;

    /// <summary>
    /// Effective display name: returns FullName if populated, otherwise concatenates FirstName and LastName.
    /// </summary>
    public string DisplayName =>
        !string.IsNullOrWhiteSpace(FullName) ? FullName.Trim() : $"{FirstName} {LastName}".Trim();

    /// <summary>
    /// Human-readable, stable, sequential per-tenant employee code (default: EMP-000001).
    /// Immutable once assigned; unique per tenant.
    /// </summary>
    public string EmployeeCode { get; set; } = string.Empty;

    /// <summary>
    /// Date of hiring / joining the organization.
    /// </summary>
    public DateTime HireDate { get; set; } = DateTime.UtcNow.Date;

    /// <summary>
    /// Logical reference to the home branch (OrganizationCore.Branch.Id).
    /// Required for active operational employees.
    /// </summary>
    public Guid? HomeBranchId { get; set; }

    /// <summary>
    /// Logical reference to the primary department (OrganizationCore.Department.Id).
    /// Must belong to HomeBranchId.
    /// </summary>
    public Guid? PrimaryDepartmentId { get; set; }

    /// <summary>
    /// Optional additional department assignments (OrganizationCore.Department.Id),
    /// all belonging to the same HomeBranchId.
    /// </summary>
    public List<Guid> AdditionalDepartmentIds { get; set; } = [];

    /// <summary>
    /// Reference to the tenant-wide Job Definition / position.
    /// </summary>
    public Guid? JobDefinitionId { get; set; }

    /// <summary>
    /// Optional reference to the tenant-wide Job Grade.
    /// </summary>
    public Guid? JobGradeId { get; set; }

    /// <summary>
    /// Direct manager (references another StaffMember in the same tenant).
    /// </summary>
    public Guid? DirectManagerId { get; set; }

    /// <summary>
    /// Optional employment end / termination date. Null while employment is active.
    /// </summary>
    public DateTime? EndDate { get; set; }

    /// <summary>
    /// Structured reason for termination (e.g. Resignation, EndOfContract, MutualAgreement, Retirement, Termination, Other).
    /// </summary>
    public string? TerminationReason { get; set; }

    /// <summary>
    /// Optional notes or comments regarding employment termination.
    /// </summary>
    public string? TerminationNotes { get; set; }

    /// <summary>
    /// Optional probation period start date.
    /// </summary>
    public DateTime? ProbationStartDate { get; set; }

    /// <summary>
    /// Optional probation period end date.
    /// </summary>
    public DateTime? ProbationEndDate { get; set; }

    /// <summary>
    /// Structured probation outcome (e.g. Pending, Passed, Extended, Failed).
    /// </summary>
    public string? ProbationOutcome { get; set; }

    /// <summary>
    /// Optional notes or justification regarding the probation evaluation.
    /// </summary>
    public string? ProbationNotes { get; set; }

    /// <summary>
    /// Workforce classification (Regular salaried/hourly, DailyWage, or Contractor).
    /// </summary>
    public Hrms.Domain.Enums.WorkerCategory WorkerCategory { get; set; } =
        Hrms.Domain.Enums.WorkerCategory.Regular;

    /// <summary>
    /// Optional trade/craft specialty (e.g., Mason, Electrician, Formwork Carpenter).
    /// </summary>
    public string? TradeSpecialty { get; set; }

    /// <summary>
    /// Subcontracting company/vendor name when <see cref="WorkerCategory"/> is Contractor.
    /// </summary>
    public string? SubcontractorName { get; set; }

    /// <summary>
    /// Subcontract agreement or PO reference number.
    /// </summary>
    public string? SubcontractReference { get; set; }

    /// <summary>
    /// Whether this worker is subject to NOSI social insurance contributions. Defaults to true.
    /// </summary>
    public bool IsSubjectToSocialInsurance { get; set; } = true;

    /// <summary>
    /// Phase 02 conceptual status: PendingStart, Active, or Ended.
    /// Backward compatible with Phase 01 IsActive checks.
    /// </summary>
    public string Status
    {
        get
        {
            if (EndDate.HasValue && EndDate.Value.Date <= DateTime.UtcNow.Date)
                return "Ended";
            if (!IsActive)
                return "Ended";
            if (HireDate.Date > DateTime.UtcNow.Date)
                return "PendingStart";
            return "Active";
        }
    }

    /// <summary>
    /// Records that this staff member is being deleted, so modules holding a cross-module
    /// pointer at it — such as CustomFields, for <c>EntityReference</c> values — can clear that
    /// pointer. Call IMMEDIATELY BEFORE the repository delete, in the same unit of work; see
    /// <c>Identity.Domain.Entities.CustomerAccount.RaiseDeletedEvent</c> for why that ordering is what makes the
    /// event atomic with the delete, and why the entity-type key lives on the entity.
    ///
    /// <para>
    /// This type is a primary <c>EntityReference</c> target, so it is the one
    /// whose references dangle first if this is not called. The key literal must stay identical to the
    /// one registered in <c>Core.Application.CoreEntityTypeCatalog</c>; a test asserts they agree.
    /// </para>
    /// </summary>
    public void RaiseDeletedEvent(bool wasSoftDeleted = true) =>
        AddDomainEvent(
            new Core.Domain.Events.EntityDeletedEvent(
                "hrms.staff-member",
                Id,
                TenantId,
                wasSoftDeleted
            )
        );
}
