using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.DTOs.Accounts;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Maps <see cref="CrmAccountPartyRef"/> entities and PartyKernel summaries to <see cref="CrmAccountDto"/>.
/// </summary>
public static class CrmAccountDtoMapper
{
    public static CrmAccountDto MapToDto(
        CrmAccountPartyRef account,
        IIdEncryptionService idEncryption,
        CrmPartyMaskedSummaryDto? partySummary = null,
        int linkedContactsCount = 0,
        int activeOpportunitiesCount = 0,
        bool isReplay = false
    )
    {
        var model = account.ToModel(
            idEncryption,
            partySummary,
            linkedContactsCount,
            activeOpportunitiesCount
        );

        return new CrmAccountDto(
            Id: model.Id,
            PartyId: model.PartyId,
            PartyTypeSnapshot: account.PartyTypeSnapshot,
            PartyLegalNameEn: model.PartyLegalNameEn,
            PartyLegalNameAr: model.PartyLegalNameAr,
            CommercialTierCode: model.CommercialTierCode,
            PreferredCurrencyCode: model.PreferredCurrencyCode,
            OwnerUserId: model.OwnerUserId,
            OwnerTeamId: model.OwnerTeamId,
            CommercialNotes: model.CommercialNotes,
            LinkedContactsCount: model.LinkedContactsCount,
            ActiveOpportunitiesCount: model.ActiveOpportunitiesCount,
            RowVersion: model.RowVersion,
            CreatedAt: account.CreatedAt,
            ModifiedAt: account.ModifiedAt,
            IsReplay: isReplay
        );
    }
}
