using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.DTOs.Contacts;
using CRM.Domain.Entities;

namespace CRM.Application.Mapping;

/// <summary>
/// Maps <see cref="CrmContactPartyRef"/> entities to <see cref="CrmContactDto"/> projections
/// via AstraFlow 2.3.0 compile-time <see cref="ToDtoProjection"/>.
/// </summary>
public static partial class CrmContactDtoMapper
{
    /// <summary>
    /// Maps a <see cref="CrmContactDtoModel"/> to a <see cref="CrmContactDtoProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CrmContactDtoProjection ToDtoProjection(this CrmContactDtoModel model);

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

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
        var baseModel = contact.ToModel(
            idEncryption,
            personSummary,
            accountSummary,
            email,
            phone
        );

        var dto = new CrmContactDtoModel
        {
            Id = baseModel.Id,
            PersonPartyId = baseModel.PersonPartyId,
            PrimaryAccountId = baseModel.PrimaryAccountId,
            PrimaryAccountNameEn = baseModel.PrimaryAccountNameEn,
            PrimaryAccountNameAr = baseModel.PrimaryAccountNameAr,
            PersonLegalNameEn = baseModel.PersonLegalNameEn,
            PersonLegalNameAr = baseModel.PersonLegalNameAr,
            JobTitleSnapshot = baseModel.JobTitleSnapshot,
            DepartmentName = baseModel.DepartmentName,
            OwnerUserId = baseModel.OwnerUserId,
            OwnerTeamId = baseModel.OwnerTeamId,
            CommercialNotes = baseModel.CommercialNotes,
            Email = baseModel.Email,
            Phone = baseModel.Phone,
            RowVersion = baseModel.RowVersion,
            CreatedAt = contact.CreatedAt,
            ModifiedAt = contact.ModifiedAt,
            IsReplay = isReplay,
        }.ToDtoProjection();

        return new CrmContactDto(
            Id: dto.Id,
            PersonPartyId: dto.PersonPartyId,
            PrimaryAccountId: dto.PrimaryAccountId,
            PrimaryAccountNameEn: dto.PrimaryAccountNameEn,
            PrimaryAccountNameAr: dto.PrimaryAccountNameAr,
            PersonLegalNameEn: dto.PersonLegalNameEn,
            PersonLegalNameAr: dto.PersonLegalNameAr,
            JobTitleSnapshot: dto.JobTitleSnapshot,
            DepartmentName: dto.DepartmentName,
            OwnerUserId: dto.OwnerUserId,
            OwnerTeamId: dto.OwnerTeamId,
            CommercialNotes: dto.CommercialNotes,
            Email: dto.Email,
            Phone: dto.Phone,
            RowVersion: dto.RowVersion,
            CreatedAt: dto.CreatedAt,
            ModifiedAt: dto.ModifiedAt,
            IsReplay: dto.IsReplay
        );
    }
}
