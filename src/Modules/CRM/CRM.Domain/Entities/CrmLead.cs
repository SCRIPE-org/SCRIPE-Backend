using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Domain.Entities;

/// <summary>
/// CRM Lead aggregate root representing an independent commercial buying intent.
/// Governed by D4/B row-level security (Owner, Team, and Manager grants).
/// </summary>
public partial class CrmLead
    : AggregateRoot<Guid>,
        ITenantAwareEntity,
        ICrmScopedRecord,
        IConcurrencyAwareEntity
{
    /// <summary>
    /// Enqueues a transactional Outbox event when a workflow transition executes <c>action.emit_event_webhook</c>.
    /// </summary>
    public void RaiseWorkflowTransitionEvent(
        string pipelineKey,
        string fromStageKey,
        string toStageKey,
        string domainEventKey,
        Guid actorUserId,
        DateTime occurredAtUtc
    )
    {
        AddDomainEvent(
            new CRM.Domain.Events.CrmWorkflowTransitionEvent(
                TenantId ?? Guid.Empty,
                "lead",
                Id,
                pipelineKey,
                fromStageKey,
                toStageKey,
                domainEventKey,
                actorUserId,
                occurredAtUtc
            )
        );
    }

    public Guid? TenantId { get; set; }

    /// <summary>
    /// User assigned as primary owner of the lead.
    /// </summary>
    public Guid? OwnerUserId { get; set; }

    /// <summary>
    /// Team assigned for shared departmental collaboration under D4/B.
    /// </summary>
    public Guid? OwnerTeamId { get; set; }

    /// <summary>
    /// Commercial subject or title of the buying intent (e.g., "Annual Academy Pitch Licensing").
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Contact person first name (B2C or contact person).
    /// </summary>
    [AuditRedacted]
    public string? FirstName { get; set; }

    /// <summary>
    /// Contact person last name.
    /// </summary>
    [AuditRedacted]
    public string? LastName { get; set; }

    /// <summary>
    /// Direct contact name (D1=B submissionContactName).
    /// </summary>
    [AuditRedacted]
    public string? ContactName
    {
        get =>
            !string.IsNullOrWhiteSpace(FirstName) || !string.IsNullOrWhiteSpace(LastName)
                ? $"{FirstName} {LastName}".Trim()
                : _contactName;
        set => _contactName = value;
    }
    private string? _contactName;

    /// <summary>
    /// Organization or prospective company name (D1=B submissionCompanyName).
    /// </summary>
    public string? CompanyName { get; set; }

    /// <summary>
    /// Raw intake company label (alias for CompanyName).
    /// </summary>
    public string? SubmissionCompanyName
    {
        get => CompanyName;
        set => CompanyName = value;
    }

    /// <summary>
    /// Raw intake contact label (alias for ContactName).
    /// </summary>
    [AuditRedacted]
    public string? SubmissionContactName
    {
        get => ContactName;
        set => ContactName = value;
    }

    /// <summary>
    /// Business email address.
    /// </summary>
    [AuditRedacted]
    public string? Email { get; set; }

    [AuditRedacted]
    public string? SubmissionEmail
    {
        get => Email;
        set => Email = value;
    }

    /// <summary>
    /// Contact phone number.
    /// </summary>
    [AuditRedacted]
    public string? Phone { get; set; }

    [AuditRedacted]
    public string? SubmissionPhone
    {
        get => Phone;
        set => Phone = value;
    }

    /// <summary>
    /// Free-form intake notes or message from prospective customer.
    /// </summary>
    [AuditRedacted]
    public new string? Notes { get; set; }

    [AuditRedacted]
    public string? SubmissionMessage
    {
        get => Notes;
        set => Notes = value;
    }

    /// <summary>
    /// Intake status of the lead (New=0, Working=1, Qualified=2, Converted=3, Disqualified=4).
    /// </summary>
    public LeadStatus Status { get; set; } = LeadStatus.New;

    /// <summary>
    /// Commercial acquisition source (e.g., Website, Referral, Pitch Day, Inbound).
    /// </summary>
    public string? Source { get; set; }

    public string? SourceCode
    {
        get => Source ?? "Website";
        set => Source = value;
    }

    /// <summary>
    /// Optional external campaign, partner, or form reference.
    /// </summary>
    public string? SourceReference { get; set; }

    /// <summary>
    /// Estimated commercial value of the inquiry.
    /// </summary>
    public decimal? EstimatedValue { get; set; }

    /// <summary>
    /// ISO 4217 Currency code (default: SAR).
    /// </summary>
    public string Currency { get; set; } = "SAR";

    /// <summary>
    /// Rationale recorded if the lead is disqualified.
    /// </summary>
    public string? DisqualificationReason { get; set; }

    /// <summary>
    /// Machine-readable code for disqualification reason.
    /// </summary>
    public string? DisqualificationReasonCode { get; set; }

    /// <summary>
    /// Detailed notes taken during lead qualification.
    /// </summary>
    [AuditRedacted]
    public string? QualificationNotes { get; set; }

    /// <summary>
    /// Timestamp when lead was qualified.
    /// </summary>
    public DateTime? QualifiedAtUtc { get; set; }

    /// <summary>
    /// User ID who performed the qualification.
    /// </summary>
    public Guid? QualifiedByUserId { get; set; }

    /// <summary>
    /// Timestamp when lead was disqualified.
    /// </summary>
    public DateTime? DisqualifiedAtUtc { get; set; }

    /// <summary>
    /// Explicit decision recorded during qualification.
    /// </summary>
    public QualificationDecision? QualificationDecision { get; set; }

    /// <summary>
    /// Optional linked Organization contact from Contacts.
    /// </summary>
    public Guid? OrganizationContactId { get; set; }

    /// <summary>
    /// Optional linked Person contact from Contacts.
    /// </summary>
    public Guid? PersonContactId { get; set; }

    /// <summary>
    /// Linked Account ID upon conversion (synced with ConvertedAccountId).
    /// </summary>
    public Guid? ConvertedAccountId { get; set; }

    /// <summary>
    /// Linked Account ID (alias synced with ConvertedAccountId).
    /// </summary>
    public Guid? AccountId
    {
        get => ConvertedAccountId;
        set => ConvertedAccountId = value;
    }

    /// <summary>
    /// Linked Contact ID upon conversion.
    /// </summary>
    public Guid? ConvertedContactId { get; set; }

    /// <summary>
    /// Linked Opportunity ID upon conversion.
    /// </summary>
    public Guid? ConvertedOpportunityId { get; set; }

    /// <summary>
    /// Timestamp when lead was converted.
    /// </summary>
    public DateTime? ConvertedAtUtc { get; set; }

    /// <summary>
    /// Optional reference to Contact Person/Organization once verified (never auto-created).
    /// </summary>
    public Guid? VerifiedContactId { get; set; }

    /// <summary>
    /// Optional Lead workflow pipeline identifier (`SCRIPE-752`).
    /// </summary>
    public Guid? PipelineId { get; set; }

    /// <summary>
    /// Optional Lead workflow stage identifier (`SCRIPE-752`).
    /// </summary>
    public Guid? StageId { get; set; }

    /// <summary>
    /// Dynamic workflow stage key for 2..N stage Lead pipelines (e.g. "lead.new", "lead.qualified", "lead.converted").
    /// </summary>
    public string? StageKey { get; set; }

    /// <summary>
    /// Snapshot of English stage label at the time of entry.
    /// </summary>
    public string? StageLabelEnSnapshot { get; set; }

    /// <summary>
    /// Snapshot of Arabic stage label at the time of entry.
    /// </summary>
    public string? StageLabelArSnapshot { get; set; }

    /// <summary>
    /// UTC timestamp when the lead entered its current workflow stage (for SLA & rotting tracking).
    /// </summary>
    public DateTime? EnteredStageAtUtc { get; set; }

    /// <summary>
    /// Concurrency token portable across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();
}
