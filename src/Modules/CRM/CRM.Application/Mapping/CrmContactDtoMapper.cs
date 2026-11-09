using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.DTOs.Contacts;
using CRM.Domain.Entities;

namespace CRM.Application.Mapping;

/// <summary>
/// Maps <see cref="CrmContactPartyRef"/> entities to <see cref="CrmContactDto"/> projections.
/// </summary>
public static class CrmContactDtoMapper
{
    public static CrmContactDto MapToDto(
        CrmContactPartyRef contact,
        IIdEncryptionService idEncryption,
        CrmPartyMaskedSummaryDto? personSummary = null,
        CrmPartyMaskedSummaryDto? accountSummary = null,
        string? email = null,
        string? phone = null,
        bool isReplay = false
    )
    {
        return new CrmContactDto(
            Id: idEncryption.Encrypt(contact.Id),
            PersonPartyId: idEncryption.Encrypt(contact.PersonPartyId),
            PrimaryAccountId: contact.PrimaryAccountId.HasValue
                ? idEncryption.Encrypt(contact.PrimaryAccountId.Value)
                : null,
            PrimaryAccountNameEn: accountSummary?.LegalNameEn,
            PrimaryAccountNameAr: accountSummary?.LegalNameAr,
            PersonLegalNameEn: personSummary?.LegalNameEn
                ?? $"Contact #{contact.Id.ToString()[..8]}",
            PersonLegalNameAr: personSummary?.LegalNameAr,
            JobTitleSnapshot: contact.JobTitleSnapshot,
            DepartmentName: contact.DepartmentName,
            OwnerUserId: contact.OwnerUserId.HasValue
                ? idEncryption.Encrypt(contact.OwnerUserId.Value)
                : null,
            OwnerTeamId: contact.OwnerTeamId.HasValue
                ? idEncryption.Encrypt(contact.OwnerTeamId.Value)
                : null,
            CommercialNotes: contact.CommercialNotes,
            Email: email,
            Phone: phone,
            RowVersion: contact.RowVersion != null
                ? Convert.ToBase64String(contact.RowVersion)
                : string.Empty,
            CreatedAt: contact.CreatedAt,
            ModifiedAt: contact.ModifiedAt,
            IsReplay: isReplay
        );
    }
}
