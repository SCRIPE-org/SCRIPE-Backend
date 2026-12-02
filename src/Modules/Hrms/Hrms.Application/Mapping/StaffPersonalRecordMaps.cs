using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat StaffPersonalRecord projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class StaffPersonalRecordModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public DateTime? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Nationality { get; set; }
    public string? MaritalStatus { get; set; }
    public string MilitaryStatus { get; set; } = string.Empty;
    public string? NationalId { get; set; }
    public string? SocialInsuranceNumber { get; set; }
    public string? TaxId { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactRelationship { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public int DependentsCount { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? Iban { get; set; }
    public string? SwiftCode { get; set; }
    public string MedicalFitnessStatus { get; set; } = string.Empty;
    public DateTime? MedicalCertificateExpiryDate { get; set; }
    public string? MedicalRestrictions { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="StaffPersonalRecord"/>.
/// </summary>
public sealed class StaffPersonalRecordDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(StaffPersonalRecordMaps),
        nameof(StaffPersonalRecordMaps.IdentityNullableDateTime)
    )]
    public DateTime? DateOfBirth { get; set; }

    public string? Gender { get; set; }
    public string? Nationality { get; set; }
    public string? MaritalStatus { get; set; }
    public string MilitaryStatus { get; set; } = string.Empty;
    public string? NationalId { get; set; }
    public string? SocialInsuranceNumber { get; set; }
    public string? TaxId { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactRelationship { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public int DependentsCount { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? Iban { get; set; }
    public string? SwiftCode { get; set; }
    public string MedicalFitnessStatus { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(StaffPersonalRecordMaps),
        nameof(StaffPersonalRecordMaps.IdentityNullableDateTime)
    )]
    public DateTime? MedicalCertificateExpiryDate { get; set; }

    public string? MedicalRestrictions { get; set; }
    public string? Notes { get; set; }

    [AstraValueConverter(
        typeof(StaffPersonalRecordMaps),
        nameof(StaffPersonalRecordMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(StaffPersonalRecordMaps),
        nameof(StaffPersonalRecordMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="StaffPersonalRecord"/>.
/// </summary>
public static partial class StaffPersonalRecordMaps
{
    [AstraGenerateMapping]
    public static partial StaffPersonalRecordDto ToDto(this StaffPersonalRecordModel model);

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static StaffPersonalRecordModel ToModel(
        this StaffPersonalRecord entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new StaffPersonalRecordModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = ids.Encrypt(entity.StaffMemberId),
            DateOfBirth = entity.DateOfBirth,
            Gender = entity.Gender,
            Nationality = entity.Nationality,
            MaritalStatus = entity.MaritalStatus,
            MilitaryStatus = entity.MilitaryStatus.ToString(),
            NationalId = entity.NationalId,
            SocialInsuranceNumber = entity.SocialInsuranceNumber,
            TaxId = entity.TaxId,
            EmergencyContactName = entity.EmergencyContactName,
            EmergencyContactRelationship = entity.EmergencyContactRelationship,
            EmergencyContactPhone = entity.EmergencyContactPhone,
            DependentsCount = entity.DependentsCount,
            BankName = entity.BankName,
            BankAccountNumber = entity.BankAccountNumber,
            Iban = entity.Iban,
            SwiftCode = entity.SwiftCode,
            MedicalFitnessStatus = entity.MedicalFitnessStatus.ToString(),
            MedicalCertificateExpiryDate = entity.MedicalCertificateExpiryDate,
            MedicalRestrictions = entity.MedicalRestrictions,
            Notes = entity.Notes,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    public static StaffPersonalRecordResponse ToResponse(
        this StaffPersonalRecord entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new StaffPersonalRecordResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.DateOfBirth,
            dto.Gender,
            dto.Nationality,
            dto.MaritalStatus,
            dto.MilitaryStatus,
            dto.NationalId,
            dto.SocialInsuranceNumber,
            dto.TaxId,
            dto.EmergencyContactName,
            dto.EmergencyContactRelationship,
            dto.EmergencyContactPhone,
            dto.DependentsCount,
            dto.BankName,
            dto.BankAccountNumber,
            dto.Iban,
            dto.SwiftCode,
            dto.MedicalFitnessStatus,
            dto.MedicalCertificateExpiryDate,
            dto.MedicalRestrictions,
            dto.Notes,
            false,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }
}
