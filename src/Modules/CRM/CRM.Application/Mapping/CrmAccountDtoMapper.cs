using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.DTOs.Accounts;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Maps <see cref="CrmAccountPartyRef"/> entities and PartyKernel summaries to <see cref="CrmAccountDto"/>
/// via AstraFlow 2.4.7 compile-time <see cref="ToDtoProjection"/>.
/// </summary>
public static partial class CrmAccountDtoMapper
{
    /// <summary>
    /// Maps a <see cref="CrmAccountDtoModel"/> to a <see cref="CrmAccountDtoProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CrmAccountDtoProjection ToDtoProjection(this CrmAccountDtoModel model);

    /// <summary>Identity converter for <see cref="PartyTypeSnapshot"/> properties.</summary>
    public static PartyTypeSnapshot IdentityPartyTypeSnapshot(PartyTypeSnapshot value) => value;

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static CrmAccountDto MapToDto(
        CrmAccountPartyRef account,
        IIdEncryptionService idEncryption,
        CrmContactMaskedSummaryDto? partySummary = null,
        int linkedContactsCount = 0,
        int activeOpportunitiesCount = 0,
        bool isReplay = false,
        IReadOnlySet<string>? restrictedFields = null
    )
    {
        var baseModel = account.ToModel(
            idEncryption,
            partySummary,
            linkedContactsCount,
            activeOpportunitiesCount
        );

        var dto = new CrmAccountDtoModel
        {
            Id = baseModel.Id,
            PartyId = baseModel.PartyId,
            PartyTypeSnapshot = account.PartyTypeSnapshot,
            PartyLegalNameEn = baseModel.PartyLegalNameEn,
            PartyLegalNameAr = baseModel.PartyLegalNameAr,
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
            PartyId: dto.PartyId,
            PartyTypeSnapshot: dto.PartyTypeSnapshot,
            PartyLegalNameEn: dto.PartyLegalNameEn,
            PartyLegalNameAr: dto.PartyLegalNameAr,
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
