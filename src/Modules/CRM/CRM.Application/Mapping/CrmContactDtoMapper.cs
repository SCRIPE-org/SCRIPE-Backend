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
        var model = contact.ToModel(
            idEncryption,
            personSummary,
            accountSummary,
            email,
            phone
        );

        return new CrmContactDto(
            Id: model.Id,
            PersonPartyId: model.PersonPartyId,
            PrimaryAccountId: model.PrimaryAccountId,
            PrimaryAccountNameEn: model.PrimaryAccountNameEn,
            PrimaryAccountNameAr: model.PrimaryAccountNameAr,
            PersonLegalNameEn: model.PersonLegalNameEn,
            PersonLegalNameAr: model.PersonLegalNameAr,
            JobTitleSnapshot: model.JobTitleSnapshot,
            DepartmentName: model.DepartmentName,
            OwnerUserId: model.OwnerUserId,
            OwnerTeamId: model.OwnerTeamId,
            CommercialNotes: model.CommercialNotes,
            Email: model.Email,
            Phone: model.Phone,
            RowVersion: model.RowVersion,
            CreatedAt: contact.CreatedAt,
            ModifiedAt: contact.ModifiedAt,
            IsReplay: isReplay
        );
    }
}
