using AstraFlow.Mapper;
using Core.Application.Abstractions;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Centralized mapper from CrmLead domain entity to CrmLeadDto,
/// enforcing ID encryption, Base64 RowVersion encoding, Field-Level Security (FLS) masking,
/// and compile-time projection via AstraFlow <see cref="ToDtoProjection"/>.
/// </summary>
public static partial class CrmLeadDtoMapper
{
    /// <summary>
    /// Maps a <see cref="CrmLeadDtoModel"/> to a <see cref="CrmLeadDtoProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CrmLeadDtoProjection ToDtoProjection(this CrmLeadDtoModel model);

    /// <summary>Identity converter for <see cref="LeadStatus"/> properties.</summary>
    public static LeadStatus IdentityLeadStatus(LeadStatus value) => value;

    /// <summary>Identity converter for nullable <see cref="decimal"/> properties.</summary>
    public static decimal? IdentityNullableDecimal(decimal? value) => value;

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Identity converter for read-only string list properties.</summary>
    public static IReadOnlyList<string> IdentityStringList(IReadOnlyList<string> value) => value;

    /// <summary>Identity converter for nullable <see cref="CRM.Domain.Enums.QualificationDecision"/> properties.</summary>
    public static CRM.Domain.Enums.QualificationDecision? IdentityQualificationDecision(
        CRM.Domain.Enums.QualificationDecision? value
    ) => value;

    public static CrmLeadDto MapToDto(
        CrmLead lead,
        HashSet<string> restrictedFields,
        IIdEncryptionService idEncryption,
        bool isReplay = false,
        CRM.Application.Common.CrmRecordDisplayNames? displayNames = null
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
        var encryptedVerifiedContactId = lead.VerifiedContactId.HasValue
            ? idEncryption.Encrypt(lead.VerifiedContactId.Value)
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
        var encryptedOrganizationContactId = lead.OrganizationContactId.HasValue
            ? idEncryption.Encrypt(lead.OrganizationContactId.Value)
            : null;
        var encryptedPersonContactId = lead.PersonContactId.HasValue
            ? idEncryption.Encrypt(lead.PersonContactId.Value)
            : null;

        var rowVersionBase64 =
            lead.RowVersion != null ? Convert.ToBase64String(lead.RowVersion) : string.Empty;

        var fullName = $"{lead.FirstName} {lead.LastName}".Trim();
        var accountDisplayName = displayNames?.AccountDisplayName
            ?? (
                !string.IsNullOrWhiteSpace(lead.CompanyName) ? lead.CompanyName.Trim()
                : !string.IsNullOrWhiteSpace(lead.SubmissionCompanyName)
                    ? lead.SubmissionCompanyName.Trim()
                : null
            );
        var primaryContactName = displayNames?.PrimaryContactName
            ?? (
                !string.IsNullOrWhiteSpace(fullName) ? fullName
                : !string.IsNullOrWhiteSpace(lead.SubmissionContactName)
                    ? lead.SubmissionContactName.Trim()
                : null
            );
        var canonicalContactDisplayName = displayNames?.CanonicalContactDisplayName
            ?? accountDisplayName
            ?? primaryContactName;
        var ownerDisplayName = displayNames?.OwnerDisplayName;

        var dto = new CrmLeadDtoModel
        {
            Id = encryptedId,
            Title = lead.Title,
            FirstName = lead.FirstName,
            LastName = lead.LastName,
            FullName = fullName,
            CompanyName = lead.CompanyName,
            SubmissionCompanyName = lead.SubmissionCompanyName,
            SubmissionContactName = lead.SubmissionContactName,
            Email = email,
            SubmissionEmail = submissionEmail,
            Phone = phone,
            SubmissionPhone = submissionPhone,
            Status = lead.Status,
            StatusName = lead.Status.ToString(),
            LifecycleStatus = lead.Status.ToString(),
            Source = lead.Source,
            SourceCode = lead.SourceCode,
            SourceReference = lead.SourceReference,
            EstimatedValue = lead.EstimatedValue,
            Currency = lead.Currency,
            Notes = lead.Notes,
            SubmissionMessage = submissionMessage,
            DisqualificationReason = lead.DisqualificationReason,
            DisqualificationReasonCode = lead.DisqualificationReasonCode,
            QualificationNotes = lead.QualificationNotes,
            QualifiedAtUtc = lead.QualifiedAtUtc,
            QualifiedByUserId = encryptedQualifiedByUserId,
            DisqualifiedAtUtc = lead.DisqualifiedAtUtc,
            ConvertedAccountId = encryptedConvertedAccountId,
            ConvertedContactId = encryptedConvertedContactId,
            ConvertedOpportunityId = encryptedConvertedOpportunityId,
            ConvertedAtUtc = lead.ConvertedAtUtc,
            VerifiedContactId = encryptedVerifiedContactId,
            OwnerUserId = encryptedOwnerUserId,
            OwnerTeamId = encryptedOwnerTeamId,
            CreatedAt = lead.CreatedAt,
            ReceivedAtUtc = lead.CreatedAt,
            RowVersion = rowVersionBase64,
            MaskedFieldKeys = maskedFieldKeys,
            IsReplay = isReplay,
            OrganizationContactId = encryptedOrganizationContactId,
            PersonContactId = encryptedPersonContactId,
            AccountId = encryptedAccountId,
            QualificationDecision = lead.QualificationDecision,
            StageKey = !string.IsNullOrWhiteSpace(lead.StageKey)
                ? lead.StageKey
                : MapDefaultLeadStageKey(lead.Status),
            StageLabelEnSnapshot = !string.IsNullOrWhiteSpace(lead.StageLabelEnSnapshot)
                ? lead.StageLabelEnSnapshot
                : lead.Status.ToString(),
            StageLabelArSnapshot = lead.StageLabelArSnapshot,
            EnteredStageAtUtc = lead.EnteredStageAtUtc ?? lead.CreatedAt,
            CanonicalContactDisplayName = canonicalContactDisplayName,
            AccountDisplayName = accountDisplayName,
            PrimaryContactName = primaryContactName,
            OwnerDisplayName = ownerDisplayName,
        }.ToDtoProjection();

        return new CrmLeadDto(
            Id: dto.Id,
            Title: dto.Title,
            FirstName: dto.FirstName,
            LastName: dto.LastName,
            FullName: dto.FullName,
            CompanyName: dto.CompanyName,
            SubmissionCompanyName: dto.SubmissionCompanyName,
            SubmissionContactName: dto.SubmissionContactName,
            Email: dto.Email,
            SubmissionEmail: dto.SubmissionEmail,
            Phone: dto.Phone,
            SubmissionPhone: dto.SubmissionPhone,
            Status: dto.Status,
            StatusName: dto.StatusName,
            LifecycleStatus: dto.LifecycleStatus,
            Source: dto.Source,
            SourceCode: dto.SourceCode,
            SourceReference: dto.SourceReference,
            EstimatedValue: dto.EstimatedValue,
            Currency: dto.Currency,
            Notes: dto.Notes,
            SubmissionMessage: dto.SubmissionMessage,
            DisqualificationReason: dto.DisqualificationReason,
            DisqualificationReasonCode: dto.DisqualificationReasonCode,
            QualificationNotes: dto.QualificationNotes,
            QualifiedAtUtc: dto.QualifiedAtUtc,
            QualifiedByUserId: dto.QualifiedByUserId,
            DisqualifiedAtUtc: dto.DisqualifiedAtUtc,
            ConvertedAccountId: dto.ConvertedAccountId,
            ConvertedContactId: dto.ConvertedContactId,
            ConvertedOpportunityId: dto.ConvertedOpportunityId,
            ConvertedAtUtc: dto.ConvertedAtUtc,
            VerifiedContactId: dto.VerifiedContactId,
            OwnerUserId: dto.OwnerUserId,
            OwnerTeamId: dto.OwnerTeamId,
            CreatedAt: dto.CreatedAt,
            ReceivedAtUtc: dto.ReceivedAtUtc,
            RowVersion: dto.RowVersion,
            MaskedFieldKeys: dto.MaskedFieldKeys,
            IsReplay: dto.IsReplay,
            OrganizationContactId: dto.OrganizationContactId,
            PersonContactId: dto.PersonContactId,
            AccountId: dto.AccountId,
            QualificationDecision: dto.QualificationDecision,
            StageKey: dto.StageKey,
            StageLabelEnSnapshot: dto.StageLabelEnSnapshot,
            StageLabelArSnapshot: dto.StageLabelArSnapshot,
            EnteredStageAtUtc: dto.EnteredStageAtUtc,
            TriggerDealConversion: false,
            CanonicalContactDisplayName: dto.CanonicalContactDisplayName,
            AccountDisplayName: dto.AccountDisplayName,
            PrimaryContactName: dto.PrimaryContactName,
            OwnerDisplayName: dto.OwnerDisplayName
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
