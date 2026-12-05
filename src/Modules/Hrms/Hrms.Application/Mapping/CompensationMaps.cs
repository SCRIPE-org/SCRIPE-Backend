using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat CompensationRecord projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class CompensationRecordModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public WageBasis WageBasis { get; set; }
    public decimal BaseRate { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? SourceContractId { get; set; }
    public string? SourceContractNumber { get; set; }
    public string? ChangeReason { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="CompensationRecord"/>.
/// </summary>
public sealed class CompensationRecordDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;

    [AstraValueConverter(typeof(CompensationMaps), nameof(CompensationMaps.IdentityWageBasis))]
    public WageBasis WageBasis { get; set; }

    public decimal BaseRate { get; set; }
    public string Currency { get; set; } = string.Empty;

    [AstraValueConverter(typeof(CompensationMaps), nameof(CompensationMaps.IdentityDateOnly))]
    public DateOnly EffectiveFrom { get; set; }

    [AstraValueConverter(
        typeof(CompensationMaps),
        nameof(CompensationMaps.IdentityNullableDateOnly)
    )]
    public DateOnly? EffectiveTo { get; set; }

    public string? SourceContractId { get; set; }
    public string? SourceContractNumber { get; set; }
    public string? ChangeReason { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(CompensationMaps), nameof(CompensationMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="CompensationRecord"/>.
/// </summary>
public static partial class CompensationMaps
{
    [AstraGenerateMapping]
    public static partial CompensationRecordDto ToDto(this CompensationRecordModel model);

    public static WageBasis IdentityWageBasis(WageBasis value) => value;

    public static DateOnly IdentityDateOnly(DateOnly value) => value;

    public static DateOnly? IdentityNullableDateOnly(DateOnly? value) => value;

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static CompensationRecordModel ToModel(
        this CompensationRecord entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new CompensationRecordModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = ids.Encrypt(entity.StaffMemberId),
            WageBasis = entity.WageBasis,
            BaseRate = entity.BaseRate,
            Currency = entity.Currency,
            EffectiveFrom = entity.EffectiveFrom,
            EffectiveTo = entity.EffectiveTo,
            SourceContractId = entity.SourceContractId.HasValue
                ? ids.Encrypt(entity.SourceContractId.Value)
                : null,
            SourceContractNumber = entity.SourceContract?.ContractNumber,
            ChangeReason = entity.ChangeReason,
            Notes = entity.Notes,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
        };
    }

    public static CompensationRecordResponse ToResponse(
        this CompensationRecord entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new CompensationRecordResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.WageBasis,
            dto.BaseRate,
            dto.Currency,
            dto.EffectiveFrom,
            dto.EffectiveTo,
            dto.SourceContractId,
            dto.SourceContractNumber,
            dto.ChangeReason,
            dto.Notes,
            dto.IsActive,
            dto.CreatedAt
        );
    }
}
