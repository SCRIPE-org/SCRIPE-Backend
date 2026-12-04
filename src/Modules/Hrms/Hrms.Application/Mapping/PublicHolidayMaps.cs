using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat PublicHoliday projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class PublicHolidayModel
{
    public string Id { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public int Year { get; set; }
    public string? BranchId { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="PublicHoliday"/>.
/// </summary>
public sealed class PublicHolidayDto
{
    public string Id { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;

    [AstraValueConverter(typeof(PublicHolidayMaps), nameof(PublicHolidayMaps.IdentityDateOnly))]
    public DateOnly Date { get; set; }

    public int Year { get; set; }
    public string? BranchId { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(PublicHolidayMaps), nameof(PublicHolidayMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="PublicHoliday"/>.
/// </summary>
public static partial class PublicHolidayMaps
{
    [AstraGenerateMapping]
    public static partial PublicHolidayDto ToDto(this PublicHolidayModel model);

    public static DateOnly IdentityDateOnly(DateOnly value) => value;

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static PublicHolidayModel ToModel(this PublicHoliday entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new PublicHolidayModel
        {
            Id = ids.Encrypt(entity.Id),
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            Date = entity.Date,
            Year = entity.Year,
            BranchId = entity.BranchId.HasValue ? ids.Encrypt(entity.BranchId.Value) : null,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
        };
    }

    public static PublicHolidayResponse ToResponse(this PublicHoliday entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new PublicHolidayResponse(
            dto.Id,
            dto.NameEn,
            dto.NameAr,
            dto.Date,
            dto.Year,
            dto.BranchId,
            dto.IsActive,
            dto.CreatedAt
        );
    }
}
