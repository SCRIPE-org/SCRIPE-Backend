using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.DTOs.Accounts;
using CRM.Domain.Entities;

namespace CRM.Application.Common;

/// <summary>
/// Centralized Field-Level Security (FLS) resolver and masking helper for <c>crm.accounts</c>
/// across list queries, 360 detail queries, and create/update command responses.
/// </summary>
internal static class CrmAccountFlsHelper
{
    internal static (
        bool MaskNameEn,
        bool MaskNameAr,
        bool MaskEmail,
        bool MaskPhone,
        bool MaskTier,
        bool MaskCurrency,
        bool MaskNotes,
        bool MaskOwnerUser,
        bool MaskOwnerTeam
    ) ResolveFlags(IReadOnlySet<string>? restrictedFields)
    {
        if (restrictedFields is null || restrictedFields.Count == 0)
            return default;

        var maskNameEn = ContainsAny(
            restrictedFields,
            "organizationNameEn",
            "contactLegalNameEn",
            "legalNameEn",
            "nameEn"
        );
        var maskNameAr = ContainsAny(
            restrictedFields,
            "organizationNameAr",
            "contactLegalNameAr",
            "legalNameAr",
            "nameAr"
        );
        var maskEmail = ContainsAny(restrictedFields, "email");
        var maskPhone = ContainsAny(restrictedFields, "phone");
        var maskTier = ContainsAny(restrictedFields, "commercialTierCode", "tierCode", "tier");
        var maskCurrency = ContainsAny(
            restrictedFields,
            "preferredCurrencyCode",
            "currencyCode",
            "currency"
        );
        var maskNotes = ContainsAny(restrictedFields, "commercialNotes", "notes");
        var maskOwnerUser = ContainsAny(restrictedFields, "ownerUserId");
        var maskOwnerTeam = ContainsAny(restrictedFields, "ownerTeamId");

        return (
            maskNameEn,
            maskNameAr,
            maskEmail,
            maskPhone,
            maskTier,
            maskCurrency,
            maskNotes,
            maskOwnerUser,
            maskOwnerTeam
        );
    }

    internal static CrmAccountDto ApplyDtoMask(
        CrmAccountDto dto,
        Guid accountId,
        IReadOnlySet<string>? restrictedFields
    )
    {
        var flags = ResolveFlags(restrictedFields);
        if (
            !flags.MaskNameEn
            && !flags.MaskNameAr
            && !flags.MaskTier
            && !flags.MaskCurrency
            && !flags.MaskNotes
            && !flags.MaskOwnerUser
            && !flags.MaskOwnerTeam
        )
        {
            return dto;
        }

        return dto with
        {
            ContactLegalNameEn = flags.MaskNameEn
                ? BuildMaskedAccountLabel(accountId)
                : dto.ContactLegalNameEn,
            ContactLegalNameAr = flags.MaskNameAr ? null : dto.ContactLegalNameAr,
            CommercialTierCode = flags.MaskTier ? null : dto.CommercialTierCode,
            PreferredCurrencyCode = flags.MaskCurrency ? null : dto.PreferredCurrencyCode,
            OwnerUserId = flags.MaskOwnerUser ? null : dto.OwnerUserId,
            OwnerTeamId = flags.MaskOwnerTeam ? null : dto.OwnerTeamId,
            CommercialNotes = flags.MaskNotes ? null : dto.CommercialNotes,
        };
    }

    internal static CrmAccount360Dto BuildAccount360Dto(
        CrmAccountContactRef account,
        CrmContactMaskedSummaryDto? contactSummary,
        IIdEncryptionService idEncryption,
        IReadOnlySet<string>? restrictedFields,
        IReadOnlyList<CrmAccountContactItemDto> contacts,
        IReadOnlyList<CrmAccountOpportunityItemDto> opportunities
    )
    {
        var flags = ResolveFlags(restrictedFields);
        var legalNameEn = flags.MaskNameEn
            ? BuildMaskedAccountLabel(account.Id)
            : contactSummary?.LegalNameEn ?? BuildMaskedAccountLabel(account.Id);

        return new CrmAccount360Dto(
            Id: idEncryption.Encrypt(account.Id),
            CanonicalContactId: idEncryption.Encrypt(account.CanonicalContactId),
            ContactTypeSnapshot: account.ContactTypeSnapshot,
            ContactLegalNameEn: legalNameEn,
            ContactLegalNameAr: flags.MaskNameAr ? null : contactSummary?.LegalNameAr,
            CommercialTierCode: flags.MaskTier ? null : account.CommercialTierCode,
            PreferredCurrencyCode: flags.MaskCurrency
                ? null
                : (account.PreferredCurrencyCode ?? "SAR"),
            OwnerUserId: !flags.MaskOwnerUser && account.OwnerUserId.HasValue
                ? idEncryption.Encrypt(account.OwnerUserId.Value)
                : null,
            OwnerTeamId: !flags.MaskOwnerTeam && account.OwnerTeamId.HasValue
                ? idEncryption.Encrypt(account.OwnerTeamId.Value)
                : null,
            CommercialNotes: flags.MaskNotes ? null : account.CommercialNotes,
            RowVersion: account.RowVersion != null
                ? Convert.ToBase64String(account.RowVersion)
                : string.Empty,
            CreatedAt: account.CreatedAt,
            ModifiedAt: account.ModifiedAt,
            Contacts: contacts,
            Opportunities: opportunities
        );
    }

    internal static string? NeutralizeSortBy(
        string? sortBy,
        (
            bool MaskNameEn,
            bool MaskNameAr,
            bool MaskEmail,
            bool MaskPhone,
            bool MaskTier,
            bool MaskCurrency,
            bool MaskNotes,
            bool MaskOwnerUser,
            bool MaskOwnerTeam
        ) flags
    )
    {
        return sortBy?.Trim().ToLowerInvariant() switch
        {
            "contactlegalnameen" or "legalnameen" or "organizationnameen" when flags.MaskNameEn =>
                null,
            "contactlegalnamear" or "legalnamear" or "organizationnamear" when flags.MaskNameAr =>
                null,
            "commercialtiercode" or "tiercode" or "tier" when flags.MaskTier => null,
            "preferredcurrencycode" or "currencycode" or "currency" when flags.MaskCurrency => null,
            _ => sortBy,
        };
    }

    private static string BuildMaskedAccountLabel(Guid accountId) =>
        $"Account #{accountId.ToString()[..8]}";

    private static bool ContainsAny(IReadOnlySet<string> set, params string[] keys)
    {
        foreach (var entry in set)
        {
            foreach (var key in keys)
            {
                if (string.Equals(entry, key, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }
}
