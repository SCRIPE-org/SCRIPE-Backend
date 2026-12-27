using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.DTOs.Contacts;
using CRM.Domain.Entities;

namespace CRM.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapping definitions for CRM Contact models using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct scalar property assignments with zero runtime allocation overhead.
/// </summary>
public static partial class CrmContactMaps
{
    /// <summary>
    /// Maps a <see cref="CrmContactModel"/> to a <see cref="ContactResponse"/>.
    /// Supports extension method invocation: <c>model.ToResponse()</c> or method group <c>CrmContactMaps.ToResponse</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial ContactResponse ToResponse(this CrmContactModel model);

    /// <summary>
    /// Maps a <see cref="CrmContactModel"/> to a compact <see cref="ContactListResponse"/>.
    /// Supports extension method invocation: <c>model.ToListResponse()</c> or method group <c>CrmContactMaps.ToListResponse</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial ContactListResponse ToListResponse(this CrmContactModel model);

    /// <summary>
    /// Extension method to convert domain entity <see cref="CrmPersonContactRef"/> into <see cref="CrmContactModel"/>
    /// for zero-allocation compile-time generated mapping.
    /// </summary>
    public static CrmContactModel ToModel(
        this CrmPersonContactRef contact,
        IIdEncryptionService idEncryption,
        CrmContactMaskedSummaryDto? personSummary = null,
        CrmContactMaskedSummaryDto? accountSummary = null,
        string? email = null,
        string? phone = null
    )
    {
        if (contact is null)
            throw new ArgumentNullException(nameof(contact));

        return new CrmContactModel
        {
            Id = idEncryption.Encrypt(contact.Id),
            PersonContactId = idEncryption.Encrypt(contact.PersonContactId),
            PrimaryAccountId = contact.PrimaryAccountId.HasValue
                ? idEncryption.Encrypt(contact.PrimaryAccountId.Value)
                : null,
            PrimaryAccountNameEn = accountSummary?.LegalNameEn,
            PrimaryAccountNameAr = accountSummary?.LegalNameAr,
            PersonLegalNameEn = personSummary?.LegalNameEn
                ?? $"Contact #{contact.Id.ToString()[..8]}",
            PersonLegalNameAr = personSummary?.LegalNameAr,
            JobTitleSnapshot = contact.JobTitleSnapshot,
            DepartmentName = contact.DepartmentName,
            OwnerUserId = contact.OwnerUserId.HasValue
                ? idEncryption.Encrypt(contact.OwnerUserId.Value)
                : null,
            OwnerTeamId = contact.OwnerTeamId.HasValue
                ? idEncryption.Encrypt(contact.OwnerTeamId.Value)
                : null,
            CommercialNotes = contact.CommercialNotes,
            Email = email,
            Phone = phone,
            RowVersion =
                contact.RowVersion != null
                    ? Convert.ToBase64String(contact.RowVersion)
                    : string.Empty,
        };
    }

    /// <summary>
    /// Maps a <see cref="CrmPersonContactRef"/> directly to a <see cref="ContactResponse"/> via <see cref="ToModel"/>.
    /// </summary>
    public static ContactResponse ToContactResponse(
        this CrmPersonContactRef contact,
        IIdEncryptionService idEncryption,
        CrmContactMaskedSummaryDto? personSummary = null,
        CrmContactMaskedSummaryDto? accountSummary = null,
        string? email = null,
        string? phone = null
    ) => contact.ToModel(idEncryption, personSummary, accountSummary, email, phone).ToResponse();

    /// <summary>
    /// Maps a <see cref="CrmPersonContactRef"/> directly to a <see cref="ContactListResponse"/> via <see cref="ToModel"/>.
    /// </summary>
    public static ContactListResponse ToContactListResponse(
        this CrmPersonContactRef contact,
        IIdEncryptionService idEncryption,
        CrmContactMaskedSummaryDto? personSummary = null,
        CrmContactMaskedSummaryDto? accountSummary = null,
        string? email = null,
        string? phone = null
    ) =>
        contact.ToModel(idEncryption, personSummary, accountSummary, email, phone).ToListResponse();
}
