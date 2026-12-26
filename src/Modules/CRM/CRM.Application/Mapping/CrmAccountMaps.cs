using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.DTOs.Accounts;
using CRM.Domain.Entities;

namespace CRM.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapping definitions for CRM Account models using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct scalar property assignments with zero runtime allocation overhead.
/// </summary>
public static partial class CrmAccountMaps
{
    /// <summary>
    /// Maps a <see cref="CrmAccountModel"/> to an <see cref="AccountResponse"/>.
    /// Supports extension method invocation: <c>model.ToResponse()</c> or method group <c>CrmAccountMaps.ToResponse</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial AccountResponse ToResponse(this CrmAccountModel model);

    /// <summary>
    /// Maps a <see cref="CrmAccountModel"/> to a compact <see cref="AccountListResponse"/>.
    /// Supports extension method invocation: <c>model.ToListResponse()</c> or method group <c>CrmAccountMaps.ToListResponse</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial AccountListResponse ToListResponse(this CrmAccountModel model);

    /// <summary>
    /// Extension method to convert domain entity <see cref="CrmAccountPartyRef"/> into <see cref="CrmAccountModel"/>
    /// for zero-allocation compile-time generated mapping.
    /// </summary>
    public static CrmAccountModel ToModel(
        this CrmAccountPartyRef account,
        IIdEncryptionService idEncryption,
        CrmContactMaskedSummaryDto? partySummary = null,
        int linkedContactsCount = 0,
        int activeOpportunitiesCount = 0
    )
    {
        if (account is null)
            throw new ArgumentNullException(nameof(account));

        return new CrmAccountModel
        {
            Id = idEncryption.Encrypt(account.Id),
            PartyId = idEncryption.Encrypt(account.PartyId),
            PartyTypeSnapshot = account.PartyTypeSnapshot.ToString(),
            PartyLegalNameEn = partySummary?.LegalNameEn
                ?? $"Account #{account.Id.ToString()[..8]}",
            PartyLegalNameAr = partySummary?.LegalNameAr,
            CommercialTierCode = account.CommercialTierCode,
            PreferredCurrencyCode = account.PreferredCurrencyCode ?? "SAR",
            OwnerUserId = account.OwnerUserId.HasValue
                ? idEncryption.Encrypt(account.OwnerUserId.Value)
                : null,
            OwnerTeamId = account.OwnerTeamId.HasValue
                ? idEncryption.Encrypt(account.OwnerTeamId.Value)
                : null,
            CommercialNotes = account.CommercialNotes,
            LinkedContactsCount = linkedContactsCount,
            ActiveOpportunitiesCount = activeOpportunitiesCount,
            RowVersion =
                account.RowVersion != null
                    ? Convert.ToBase64String(account.RowVersion)
                    : string.Empty,
        };
    }

    /// <summary>
    /// Maps a <see cref="CrmAccountPartyRef"/> directly to an <see cref="AccountResponse"/> via <see cref="ToModel"/>.
    /// </summary>
    public static AccountResponse ToAccountResponse(
        this CrmAccountPartyRef account,
        IIdEncryptionService idEncryption,
        CrmContactMaskedSummaryDto? partySummary = null,
        int linkedContactsCount = 0,
        int activeOpportunitiesCount = 0
    ) =>
        account
            .ToModel(idEncryption, partySummary, linkedContactsCount, activeOpportunitiesCount)
            .ToResponse();

    /// <summary>
    /// Maps a <see cref="CrmAccountPartyRef"/> directly to an <see cref="AccountListResponse"/> via <see cref="ToModel"/>.
    /// </summary>
    public static AccountListResponse ToAccountListResponse(
        this CrmAccountPartyRef account,
        IIdEncryptionService idEncryption,
        CrmContactMaskedSummaryDto? partySummary = null,
        int linkedContactsCount = 0,
        int activeOpportunitiesCount = 0
    ) =>
        account
            .ToModel(idEncryption, partySummary, linkedContactsCount, activeOpportunitiesCount)
            .ToListResponse();
}
