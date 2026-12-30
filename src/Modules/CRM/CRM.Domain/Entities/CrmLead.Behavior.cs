using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Domain.Entities;

/// <summary>
/// Domain lifecycle state transitions and qualification behaviors for <see cref="CrmLead"/>.
/// </summary>
public partial class CrmLead
    : AggregateRoot<Guid>,
        ITenantAwareEntity,
        ICrmScopedRecord,
        IConcurrencyAwareEntity
{
    /// <summary>
    /// Advances the concurrency token when mutating lead state.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Indicates whether the lead has reached a terminal state (Converted or Disqualified).
    /// </summary>
    public bool IsTerminal => Status is LeadStatus.Converted or LeadStatus.Disqualified;

    /// <summary>
    /// Qualifies the lead and records qualification decision and actor metadata.
    /// </summary>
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
        SyncLifecycleStage(LeadStatus.Qualified);
        AdvanceRowVersion();
    }

    /// <summary>
    /// Disqualifies the lead with a required reason and optional categorical code.
    /// </summary>
    public void Disqualify(string reason, string? reasonCode = null)
    {
        if (IsTerminal)
        {
            throw new InvalidOperationException(
                $"Cannot disqualify lead in terminal state {Status}."
            );
        }
        Status = LeadStatus.Disqualified;
        QualificationDecision = Enums.QualificationDecision.Disqualified;
        DisqualificationReason = reason;
        DisqualificationReasonCode = reasonCode;
        DisqualifiedAtUtc = DateTime.UtcNow;
        SyncLifecycleStage(LeadStatus.Disqualified);
        AdvanceRowVersion();
    }

    /// <summary>
    /// Links an organization and/or person contact from Contacts to the lead.
    /// </summary>
    public void LinkContact(Guid? organizationContactId, Guid? personContactId, Guid? accountId = null)
    {
        if (IsTerminal)
        {
            throw new InvalidOperationException(
                $"Cannot link contact to lead in terminal state {Status}."
            );
        }
        OrganizationContactId = organizationContactId;
        PersonContactId = personContactId;
        if (accountId.HasValue)
        {
            AccountId = accountId;
        }
        VerifiedContactId = organizationContactId ?? personContactId ?? VerifiedContactId;
        AdvanceRowVersion();
    }

    /// <summary>
    /// Marks the lead as converted into a commercial opportunity, account, and contact.
    /// </summary>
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
        SyncLifecycleStage(LeadStatus.Converted);
        AdvanceRowVersion();
    }

    /// <summary>
    /// Reverts a previously converted lead back to an active or disqualified status.
    /// </summary>
    public void RevertConversion(
        LeadStatus targetStatus,
        Guid? actorUserId = null,
        string? notes = null,
        string? disqualificationReason = null,
        string? disqualificationReasonCode = null
    )
    {
        if (Status != LeadStatus.Converted)
        {
            throw new InvalidOperationException(
                $"Cannot revert conversion on lead in state {Status}."
            );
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
            DisqualificationReason = disqualificationReason
                ?? disqualificationReasonCode
                ?? "Reverted and disqualified";
            DisqualificationReasonCode = disqualificationReasonCode;
            DisqualifiedAtUtc = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(notes))
            {
                QualificationNotes = notes;
            }
        }

        SyncLifecycleStage(Status);
        AdvanceRowVersion();
    }

    /// <summary>
    /// Transitions the lead to Working status and clears prior qualification decisions if applicable.
    /// </summary>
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
            SyncLifecycleStage(LeadStatus.Working);
            AdvanceRowVersion();
        }
    }
}
