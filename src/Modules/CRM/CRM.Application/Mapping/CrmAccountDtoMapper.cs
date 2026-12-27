using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.DTOs.Accounts;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Maps <see cref="CrmAccountContactRef"/> entities and Contacts summaries to <see cref="CrmAccountDto"/>
/// via AstraFlow 2.4.7 compile-time <see cref="ToDtoProjection"/>.
/// </summary>
public static partial class CrmAccountDtoMapper
{
    /// <summary>
    /// Maps a <see cref="CrmAccountDtoModel"/> to a <see cref="CrmAccountDtoProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CrmAccountDtoProjection ToDtoProjection(this CrmAccountDtoModel model);

    /// <summary>Identity converter for <see cref="ContactTypeSnapshot"/> properties.</summary>
    public static ContactTypeSnapshot IdentityContactTypeSnapshot(ContactTypeSnapshot value) => value;

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static CrmAccountDto MapToDto(
        CrmAccountContactRef account,
        IIdEncryptionService idEncryption,
        CrmContactMaskedSummaryDto? contactSummary = null,
        int linkedContactsCount = 0,
        int activeOpportunitiesCount = 0,
        bool isReplay = false,
        IReadOnlySet<string>? restrictedFields = null
    )
    {
        var baseModel = account.ToModel(
            idEncryption,
            contactSummary,
            linkedContactsCount,
            activeOpportunitiesCount
        );

        var dto = new CrmAccountDtoModel
        {
            Id = baseModel.Id,
            CanonicalContactId = baseModel.CanonicalContactId,
            ContactTypeSnapshot = account.ContactTypeSnapshot,
            ContactLegalNameEn = baseModel.ContactLegalNameEn,
            ContactLegalNameAr = baseModel.ContactLegalNameAr,
            CommercialTierCode = baseModel.CommercialTierCode,
            PreferredCurrencyCode = baseModel.PreferredCurrencyCode,
            OwnerUserId = baseModel.OwnerUserId,
            OwnerTeamId = baseModel.OwnerTeamId,
            CommercialNotes = baseModel.CommercialNotes,
            LinkedContactsCount = baseModel.LinkedContactsCount,
            ActiveOpportunitiesCount = baseModel.ActiveOpportunitiesCount,
            RowVersion = baseModel.RowVersion,
            CreatedAt = account.CreatedAt,
            ModifiedAt = account.ModifiedAt,
            IsReplay = isReplay,
        }.ToDtoProjection();

        var mapped = new CrmAccountDto(
            Id: dto.Id,
            CanonicalContactId: dto.CanonicalContactId,
            ContactTypeSnapshot: dto.ContactTypeSnapshot,
            ContactLegalNameEn: dto.ContactLegalNameEn,
            ContactLegalNameAr: dto.ContactLegalNameAr,
            CommercialTierCode: dto.CommercialTierCode,
            PreferredCurrencyCode: dto.PreferredCurrencyCode,
            OwnerUserId: dto.OwnerUserId,
            OwnerTeamId: dto.OwnerTeamId,
            CommercialNotes: dto.CommercialNotes,
            LinkedContactsCount: dto.LinkedContactsCount,
            ActiveOpportunitiesCount: dto.ActiveOpportunitiesCount,
            RowVersion: dto.RowVersion,
            CreatedAt: dto.CreatedAt,
            ModifiedAt: dto.ModifiedAt,
            IsReplay: dto.IsReplay
        );

        return Common.CrmAccountFlsHelper.ApplyDtoMask(mapped, account.Id, restrictedFields);
    }
}
