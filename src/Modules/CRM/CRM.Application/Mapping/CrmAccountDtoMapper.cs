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
        return new CrmAccountDto(
            Id: idEncryption.Encrypt(account.Id),
            PartyId: idEncryption.Encrypt(account.PartyId),
            PartyTypeSnapshot: account.PartyTypeSnapshot,
            PartyLegalNameEn: partySummary?.LegalNameEn ?? $"Account #{account.Id.ToString()[..8]}",
            PartyLegalNameAr: partySummary?.LegalNameAr,
            CommercialTierCode: account.CommercialTierCode,
            PreferredCurrencyCode: account.PreferredCurrencyCode ?? "SAR",
            OwnerUserId: account.OwnerUserId.HasValue
                ? idEncryption.Encrypt(account.OwnerUserId.Value)
                : null,
            OwnerTeamId: account.OwnerTeamId.HasValue
                ? idEncryption.Encrypt(account.OwnerTeamId.Value)
                : null,
            CommercialNotes: account.CommercialNotes,
            LinkedContactsCount: linkedContactsCount,
            ActiveOpportunitiesCount: activeOpportunitiesCount,
            RowVersion: account.RowVersion != null
                ? Convert.ToBase64String(account.RowVersion)
                : string.Empty,
            CreatedAt: account.CreatedAt,
            ModifiedAt: account.ModifiedAt,
            IsReplay: isReplay
        );
    }
}
