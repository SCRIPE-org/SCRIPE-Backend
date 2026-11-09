using Core.Application.Abstractions;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Centralized mapper from CrmLead domain entity to CrmLeadDto,
/// enforcing ID encryption, Base64 RowVersion encoding, and Field-Level Security (FLS) masking.
/// </summary>
public static class CrmLeadDtoMapper
{
    public static CrmLeadDto MapToDto(
        CrmLead lead,
        HashSet<string> restrictedFields,
        IIdEncryptionService idEncryption,
        bool isReplay = false
    )
    {
        var maskedFieldKeys = new List<string>();

        var email = lead.Email;
        var submissionEmail = lead.SubmissionEmail;
        if (
            restrictedFields.Contains("email", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("submissionEmail", StringComparer.OrdinalIgnoreCase)
        )
        {
            email = null;
            submissionEmail = null;
            maskedFieldKeys.Add("submissionEmail");
        }

        var phone = lead.Phone;
        var submissionPhone = lead.SubmissionPhone;
        if (
            restrictedFields.Contains("phone", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("submissionPhone", StringComparer.OrdinalIgnoreCase)
        )
        {
            phone = null;
            submissionPhone = null;
            maskedFieldKeys.Add("submissionPhone");
        }

        var submissionMessage = lead.SubmissionMessage;
        if (
            restrictedFields.Contains("submissionMessage", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("message", StringComparer.OrdinalIgnoreCase)
        )
        {
            submissionMessage = null;
            maskedFieldKeys.Add("submissionMessage");
        }

        var encryptedId = idEncryption.Encrypt(lead.Id);
        var encryptedOwnerUserId = lead.OwnerUserId.HasValue
            ? idEncryption.Encrypt(lead.OwnerUserId.Value)
            : string.Empty;
        var encryptedOwnerTeamId = lead.OwnerTeamId.HasValue
            ? idEncryption.Encrypt(lead.OwnerTeamId.Value)
            : null;
        var encryptedVerifiedPartyId = lead.VerifiedPartyId.HasValue
            ? idEncryption.Encrypt(lead.VerifiedPartyId.Value)
            : null;
        var encryptedQualifiedByUserId = lead.QualifiedByUserId.HasValue
            ? idEncryption.Encrypt(lead.QualifiedByUserId.Value)
            : null;
        var effectiveAccountId = lead.AccountId ?? lead.ConvertedAccountId;
        var encryptedAccountId = effectiveAccountId.HasValue
            ? idEncryption.Encrypt(effectiveAccountId.Value)
            : null;
        var encryptedConvertedAccountId = lead.ConvertedAccountId.HasValue
            ? idEncryption.Encrypt(lead.ConvertedAccountId.Value)
            : null;
        var encryptedConvertedContactId = lead.ConvertedContactId.HasValue
            ? idEncryption.Encrypt(lead.ConvertedContactId.Value)
            : null;
        var encryptedConvertedOpportunityId = lead.ConvertedOpportunityId.HasValue
            ? idEncryption.Encrypt(lead.ConvertedOpportunityId.Value)
            : null;
        var encryptedOrganizationPartyId = lead.OrganizationPartyId.HasValue
            ? idEncryption.Encrypt(lead.OrganizationPartyId.Value)
            : null;
        var encryptedPersonPartyId = lead.PersonPartyId.HasValue
            ? idEncryption.Encrypt(lead.PersonPartyId.Value)
            : null;

        var rowVersionBase64 =
            lead.RowVersion != null ? Convert.ToBase64String(lead.RowVersion) : string.Empty;

        return new CrmLeadDto(
            Id: encryptedId,
            Title: lead.Title,
            FirstName: lead.FirstName,
            LastName: lead.LastName,
            FullName: $"{lead.FirstName} {lead.LastName}".Trim(),
            CompanyName: lead.CompanyName,
            SubmissionCompanyName: lead.SubmissionCompanyName,
            SubmissionContactName: lead.SubmissionContactName,
            Email: email,
            SubmissionEmail: submissionEmail,
            Phone: phone,
            SubmissionPhone: submissionPhone,
            Status: lead.Status,
            StatusName: lead.Status.ToString(),
            LifecycleStatus: lead.Status.ToString(),
            Source: lead.Source,
            SourceCode: lead.SourceCode,
            SourceReference: lead.SourceReference,
            EstimatedValue: lead.EstimatedValue,
            Currency: lead.Currency,
            Notes: lead.Notes,
            SubmissionMessage: submissionMessage,
            DisqualificationReason: lead.DisqualificationReason,
            DisqualificationReasonCode: lead.DisqualificationReasonCode,
            QualificationNotes: lead.QualificationNotes,
            QualifiedAtUtc: lead.QualifiedAtUtc,
            QualifiedByUserId: encryptedQualifiedByUserId,
            DisqualifiedAtUtc: lead.DisqualifiedAtUtc,
            ConvertedAccountId: encryptedConvertedAccountId,
            ConvertedContactId: encryptedConvertedContactId,
            ConvertedOpportunityId: encryptedConvertedOpportunityId,
            ConvertedAtUtc: lead.ConvertedAtUtc,
            VerifiedPartyId: encryptedVerifiedPartyId,
            OwnerUserId: encryptedOwnerUserId,
            OwnerTeamId: encryptedOwnerTeamId,
            CreatedAt: lead.CreatedAt,
            ReceivedAtUtc: lead.CreatedAt,
            RowVersion: rowVersionBase64,
            MaskedFieldKeys: maskedFieldKeys,
            IsReplay: isReplay,
            OrganizationPartyId: encryptedOrganizationPartyId,
            PersonPartyId: encryptedPersonPartyId,
            AccountId: encryptedAccountId,
            QualificationDecision: lead.QualificationDecision,
            StageKey: !string.IsNullOrWhiteSpace(lead.StageKey)
                ? lead.StageKey
                : MapDefaultLeadStageKey(lead.Status),
            StageLabelEnSnapshot: !string.IsNullOrWhiteSpace(lead.StageLabelEnSnapshot)
                ? lead.StageLabelEnSnapshot
                : lead.Status.ToString(),
            StageLabelArSnapshot: lead.StageLabelArSnapshot,
            EnteredStageAtUtc: lead.EnteredStageAtUtc ?? lead.CreatedAt
        );
    }

    private static string MapDefaultLeadStageKey(CRM.Domain.Enums.LeadStatus status) =>
        status switch
        {
            CRM.Domain.Enums.LeadStatus.New => "lead.new",
            CRM.Domain.Enums.LeadStatus.Working => "lead.working",
            CRM.Domain.Enums.LeadStatus.Qualified => "lead.qualified",
            CRM.Domain.Enums.LeadStatus.Converted => "lead.converted",
            CRM.Domain.Enums.LeadStatus.Disqualified => "lead.disqualified",
            _ => "lead.new",
        };
}
