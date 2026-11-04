using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Common;
using CRM.Domain.Enums;

namespace CRM.Domain.Entities;

/// <summary>
/// CRM Lead aggregate root representing an independent commercial buying intent.
/// Governed by D4/B row-level security (Owner, Team, and Manager grants).
/// </summary>
public class CrmLead : AuditableEntity<Guid>, ITenantAwareEntity, ICrmScopedRecord, IConcurrencyAwareEntity
{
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
    public string? FirstName { get; set; }

    /// <summary>
    /// Contact person last name.
    /// </summary>
    public string? LastName { get; set; }

    /// <summary>
    /// Direct contact name (D1=B submissionContactName).
    /// </summary>
    public string? ContactName
    {
        get => !string.IsNullOrWhiteSpace(FirstName) || !string.IsNullOrWhiteSpace(LastName)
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
    public string? SubmissionContactName
    {
        get => ContactName;
        set => ContactName = value;
    }

    /// <summary>
    /// Business email address.
    /// </summary>
    public string? Email { get; set; }

    public string? SubmissionEmail
    {
        get => Email;
        set => Email = value;
    }

    /// <summary>
    /// Contact phone number.
    /// </summary>
    public string? Phone { get; set; }

    public string? SubmissionPhone
    {
        get => Phone;
        set => Phone = value;
    }

    /// <summary>
    /// Free-form intake notes or message from prospective customer.
    /// </summary>
    public new string? Notes { get; set; }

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
    /// Optional linked Organization party from PartyKernel.
    /// </summary>
    public Guid? OrganizationPartyId { get; set; }

    /// <summary>
    /// Optional linked Person party from PartyKernel.
    /// </summary>
    public Guid? PersonPartyId { get; set; }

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
    /// Optional reference to Party Person/Organization once verified (never auto-created).
    /// </summary>
    public Guid? VerifiedPartyId { get; set; }

    /// <summary>
    /// Concurrency token portable across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    public bool IsTerminal => Status is LeadStatus.Converted or LeadStatus.Disqualified;

    public void Qualify(Guid? qualifiedByUserId = null, string? notes = null)
    {
        if (Status == LeadStatus.Converted)
        {
            throw new InvalidOperationException($"Cannot qualify lead in terminal state {Status}.");
        }
        Status = LeadStatus.Qualified;
        QualificationDecision = Enums.QualificationDecision.Qualified;
        QualifiedAtUtc = DateTime.UtcNow;
        QualifiedByUserId = qualifiedByUserId;
        if (notes != null)
        {
            QualificationNotes = notes;
        }
        DisqualificationReason = null;
        DisqualificationReasonCode = null;
        DisqualifiedAtUtc = null;
        AdvanceRowVersion();
    }

    public void Disqualify(string reason, string? reasonCode = null)
    {
        if (IsTerminal)
        {
            throw new InvalidOperationException($"Cannot disqualify lead in terminal state {Status}.");
        }
        Status = LeadStatus.Disqualified;
        QualificationDecision = Enums.QualificationDecision.Disqualified;
        DisqualificationReason = reason;
        DisqualificationReasonCode = reasonCode;
        DisqualifiedAtUtc = DateTime.UtcNow;
        AdvanceRowVersion();
    }

    public void LinkParty(Guid? organizationPartyId, Guid? personPartyId, Guid? accountId = null)
    {
        if (IsTerminal)
        {
            throw new InvalidOperationException($"Cannot link party to lead in terminal state {Status}.");
        }
        OrganizationPartyId = organizationPartyId;
        PersonPartyId = personPartyId;
        if (accountId.HasValue)
        {
            AccountId = accountId;
        }
        VerifiedPartyId = organizationPartyId ?? personPartyId ?? VerifiedPartyId;
        AdvanceRowVersion();
    }

    public void Convert(Guid opportunityId, Guid? accountId = null, Guid? contactId = null)
    {
        if (IsTerminal)
        {
            throw new InvalidOperationException($"Cannot convert lead in terminal state {Status}.");
        }
        Status = LeadStatus.Converted;
        ConvertedOpportunityId = opportunityId;
        if (accountId.HasValue)
        {
            ConvertedAccountId = accountId;
        }
        if (contactId.HasValue)
        {
            ConvertedContactId = contactId;
        }
        ConvertedAtUtc = DateTime.UtcNow;
        AdvanceRowVersion();
    }

    public void RevertConversion(LeadStatus targetStatus, Guid? actorUserId = null, string? notes = null, string? disqualificationReason = null, string? disqualificationReasonCode = null)
    {
        if (Status != LeadStatus.Converted)
        {
            throw new InvalidOperationException($"Cannot revert conversion on lead in state {Status}.");
        }

        ConvertedOpportunityId = null;
        ConvertedAtUtc = null;

        if (targetStatus == LeadStatus.Qualified)
        {
            Status = LeadStatus.Qualified;
            QualificationDecision = Enums.QualificationDecision.Qualified;
            QualifiedAtUtc ??= DateTime.UtcNow;
            if (actorUserId.HasValue)
            {
                QualifiedByUserId = actorUserId;
            }
            if (!string.IsNullOrWhiteSpace(notes))
            {
                QualificationNotes = notes;
            }
            DisqualificationReason = null;
            DisqualificationReasonCode = null;
            DisqualifiedAtUtc = null;
        }
        else if (targetStatus == LeadStatus.Working)
        {
            Status = LeadStatus.Working;
            QualificationDecision = null;
            QualifiedAtUtc = null;
            QualifiedByUserId = null;
            DisqualificationReason = null;
            DisqualificationReasonCode = null;
            DisqualifiedAtUtc = null;
        }
        else if (targetStatus == LeadStatus.New)
        {
            Status = LeadStatus.New;
            QualificationDecision = null;
            QualifiedAtUtc = null;
            QualifiedByUserId = null;
            DisqualificationReason = null;
            DisqualificationReasonCode = null;
            DisqualifiedAtUtc = null;
        }
        else if (targetStatus == LeadStatus.Disqualified)
        {
            Status = LeadStatus.Disqualified;
            QualificationDecision = Enums.QualificationDecision.Disqualified;
            DisqualificationReason = disqualificationReason ?? disqualificationReasonCode ?? "Reverted and disqualified";
            DisqualificationReasonCode = disqualificationReasonCode;
            DisqualifiedAtUtc = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(notes))
            {
                QualificationNotes = notes;
            }
        }

        AdvanceRowVersion();
    }

    public void MarkWorking()
    {
        if (Status is LeadStatus.New or LeadStatus.Qualified or LeadStatus.Disqualified)
        {
            Status = LeadStatus.Working;
            if (QualificationDecision.HasValue)
            {
                QualificationDecision = null;
                QualifiedAtUtc = null;
                QualifiedByUserId = null;
                DisqualificationReason = null;
                DisqualificationReasonCode = null;
                DisqualifiedAtUtc = null;
            }
            AdvanceRowVersion();
        }
    }

    public void TransitionStage(LeadStatus targetStatus)
    {
        if (Status == LeadStatus.Converted)
        {
            throw new InvalidOperationException("Cannot transition a lead that has already been converted.");
        }

        if (targetStatus == LeadStatus.Working)
        {
            MarkWorking();
        }
        else if (targetStatus == LeadStatus.New)
        {
            Status = LeadStatus.New;
            QualificationDecision = null;
            QualifiedAtUtc = null;
            QualifiedByUserId = null;
            DisqualificationReason = null;
            DisqualificationReasonCode = null;
            DisqualifiedAtUtc = null;
            AdvanceRowVersion();
        }
        else if (targetStatus == LeadStatus.Qualified)
        {
            Status = LeadStatus.Qualified;
            QualificationDecision = Enums.QualificationDecision.Qualified;
            QualifiedAtUtc ??= DateTime.UtcNow;
            DisqualificationReason = null;
            DisqualificationReasonCode = null;
            DisqualifiedAtUtc = null;
            AdvanceRowVersion();
        }
    }

    public void MarkContacted() => MarkWorking();

    public void AssignOwner(Guid ownerUserId, Guid? ownerTeamId)
    {
        OwnerUserId = ownerUserId;
        OwnerTeamId = ownerTeamId;
        AdvanceRowVersion();
    }
}
