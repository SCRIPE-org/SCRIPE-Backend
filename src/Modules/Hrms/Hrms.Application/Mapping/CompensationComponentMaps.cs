using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat CompensationComponent projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class CompensationComponentModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public CompensationComponentCategory Category { get; set; }
    public CompensationComponentFrequency Frequency { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Code { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsTaxable { get; set; }
    public bool IsSubjectToSocialInsurance { get; set; }
    public CompensationComponentStatus Status { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelledByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="CompensationComponent"/>.
/// </summary>
public sealed class CompensationComponentDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(CompensationComponentMaps),
        nameof(CompensationComponentMaps.IdentityCategory)
    )]
    public CompensationComponentCategory Category { get; set; }

    [AstraValueConverter(
        typeof(CompensationComponentMaps),
        nameof(CompensationComponentMaps.IdentityFrequency)
    )]
    public CompensationComponentFrequency Frequency { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Code { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(CompensationComponentMaps),
        nameof(CompensationComponentMaps.IdentityDateOnly)
    )]
    public DateOnly EffectiveFrom { get; set; }

    [AstraValueConverter(
        typeof(CompensationComponentMaps),
        nameof(CompensationComponentMaps.IdentityNullableDateOnly)
    )]
    public DateOnly? EffectiveTo { get; set; }

    public bool IsTaxable { get; set; }
    public bool IsSubjectToSocialInsurance { get; set; }

    [AstraValueConverter(
        typeof(CompensationComponentMaps),
        nameof(CompensationComponentMaps.IdentityStatus)
    )]
    public CompensationComponentStatus Status { get; set; }

    public string? CancellationReason { get; set; }

    [AstraValueConverter(
        typeof(CompensationComponentMaps),
        nameof(CompensationComponentMaps.IdentityNullableDateTime)
    )]
    public DateTime? CancelledAt { get; set; }

    public string? CancelledByUserId { get; set; }

    [AstraValueConverter(
        typeof(CompensationComponentMaps),
        nameof(CompensationComponentMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="CompensationComponent"/>.
/// </summary>
public static partial class CompensationComponentMaps
{
    [AstraGenerateMapping]
    public static partial CompensationComponentDto ToDto(this CompensationComponentModel model);

    public static CompensationComponentCategory IdentityCategory(
        CompensationComponentCategory value
    ) => value;

    public static CompensationComponentFrequency IdentityFrequency(
        CompensationComponentFrequency value
    ) => value;

    public static CompensationComponentStatus IdentityStatus(CompensationComponentStatus value) =>
        value;

    public static DateOnly IdentityDateOnly(DateOnly value) => value;

    public static DateOnly? IdentityNullableDateOnly(DateOnly? value) => value;

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static CompensationComponentModel ToModel(
        this CompensationComponent entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new CompensationComponentModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = ids.Encrypt(entity.StaffMemberId),
            Category = entity.Category,
            Frequency = entity.Frequency,
            Title = entity.Title,
            Code = entity.Code,
            Amount = entity.Amount,
            Currency = entity.Currency,
            EffectiveFrom = entity.EffectiveFrom,
            EffectiveTo = entity.EffectiveTo,
            IsTaxable = entity.IsTaxable,
            IsSubjectToSocialInsurance = entity.IsSubjectToSocialInsurance,
            Status = entity.Status,
            CancellationReason = entity.CancellationReason,
            CancelledAt = entity.CancelledAt,
            CancelledByUserId = entity.CancelledByUserId.HasValue
                ? ids.Encrypt(entity.CancelledByUserId.Value)
                : null,
            CreatedAt = entity.CreatedAt,
        };
    }

    public static CompensationComponentResponse ToResponse(
        this CompensationComponent entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new CompensationComponentResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.Category,
            dto.Frequency,
            dto.Title,
            dto.Code,
            dto.Amount,
            dto.Currency,
            dto.EffectiveFrom,
            dto.EffectiveTo,
            dto.IsTaxable,
            dto.IsSubjectToSocialInsurance,
            dto.Status,
            dto.CancellationReason,
            dto.CancelledAt,
            dto.CancelledByUserId,
            dto.CreatedAt
        );
    }
}
