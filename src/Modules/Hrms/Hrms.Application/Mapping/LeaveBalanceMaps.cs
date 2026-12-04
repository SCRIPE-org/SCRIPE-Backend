using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat LeaveBalance projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class LeaveBalanceModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public int LeaveYear { get; set; }
    public decimal EntitledDays { get; set; }
    public decimal OpeningBalanceDays { get; set; }
    public decimal CarriedOverDays { get; set; }
    public decimal AdjustedDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal RemainingDays { get; set; }
    public int PriorServiceYears { get; set; }
    public bool HasVerifiedDisability { get; set; }
    public bool IsHazardousLocation { get; set; }
    public decimal? CompanyPolicyDaysOverride { get; set; }
    public string EntitlementRuleApplied { get; set; } = string.Empty;
    public bool RequiresReview { get; set; }
    public string? ReviewReason { get; set; }
    public string? Notes { get; set; }
    public DateTime LastUpdatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="LeaveBalance"/>.
/// </summary>
public sealed class LeaveBalanceDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public int LeaveYear { get; set; }
    public decimal EntitledDays { get; set; }
    public decimal OpeningBalanceDays { get; set; }
    public decimal CarriedOverDays { get; set; }
    public decimal AdjustedDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal RemainingDays { get; set; }
    public int PriorServiceYears { get; set; }
    public bool HasVerifiedDisability { get; set; }
    public bool IsHazardousLocation { get; set; }
    public decimal? CompanyPolicyDaysOverride { get; set; }
    public string EntitlementRuleApplied { get; set; } = string.Empty;
    public bool RequiresReview { get; set; }
    public string? ReviewReason { get; set; }
    public string? Notes { get; set; }

    [AstraValueConverter(typeof(LeaveBalanceMaps), nameof(LeaveBalanceMaps.IdentityDateTime))]
    public DateTime LastUpdatedAt { get; set; }
}

/// <summary>
/// Flat LeaveBalanceMovement projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class LeaveBalanceMovementModel
{
    public string Id { get; set; } = string.Empty;
    public string LeaveBalanceId { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public LeaveBalanceMovementType MovementType { get; set; }
    public decimal AmountDays { get; set; }
    public decimal BalanceAfter { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? ReferenceId { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="LeaveBalanceMovement"/>.
/// </summary>
public sealed class LeaveBalanceMovementDto
{
    public string Id { get; set; } = string.Empty;
    public string LeaveBalanceId { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;

    [AstraValueConverter(typeof(LeaveBalanceMaps), nameof(LeaveBalanceMaps.IdentityMovementType))]
    public LeaveBalanceMovementType MovementType { get; set; }

    public decimal AmountDays { get; set; }
    public decimal BalanceAfter { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? ReferenceId { get; set; }
    public string? IdempotencyKey { get; set; }

    [AstraValueConverter(typeof(LeaveBalanceMaps), nameof(LeaveBalanceMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="LeaveBalance"/> and <see cref="LeaveBalanceMovement"/>.
/// </summary>
public static partial class LeaveBalanceMaps
{
    [AstraGenerateMapping]
    public static partial LeaveBalanceDto ToDto(this LeaveBalanceModel model);

    [AstraGenerateMapping]
    public static partial LeaveBalanceMovementDto ToMovementDto(
        this LeaveBalanceMovementModel model
    );

    public static LeaveBalanceMovementType IdentityMovementType(LeaveBalanceMovementType value) =>
        value;

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static LeaveBalanceModel ToModel(this LeaveBalance balance, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(ids);

        return new LeaveBalanceModel
        {
            Id = ids.Encrypt(balance.Id),
            StaffMemberId = ids.Encrypt(balance.StaffMemberId),
            LeaveYear = balance.LeaveYear,
            EntitledDays = balance.EntitledDays,
            OpeningBalanceDays = balance.OpeningBalanceDays,
            CarriedOverDays = balance.CarriedOverDays,
            AdjustedDays = balance.AdjustedDays,
            UsedDays = balance.UsedDays,
            RemainingDays = balance.RemainingDays,
            PriorServiceYears = balance.PriorServiceYears,
            HasVerifiedDisability = balance.HasVerifiedDisability,
            IsHazardousLocation = balance.IsHazardousLocation,
            CompanyPolicyDaysOverride = balance.CompanyPolicyDaysOverride,
            EntitlementRuleApplied = balance.EntitlementRuleApplied ?? string.Empty,
            RequiresReview = balance.RequiresReview,
            ReviewReason = balance.ReviewReason,
            Notes = balance.Notes,
            LastUpdatedAt = balance.ModifiedAt ?? balance.CreatedAt,
        };
    }

    public static LeaveBalanceResponse ToResponse(this LeaveBalance balance, SecureIdMapper ids)
    {
        var dto = balance.ToModel(ids).ToDto();
        return new LeaveBalanceResponse(
            dto.Id,
            dto.StaffMemberId,
            string.Empty,
            string.Empty,
            dto.LeaveYear,
            dto.EntitledDays,
            dto.OpeningBalanceDays,
            dto.CarriedOverDays,
            dto.AdjustedDays,
            dto.UsedDays,
            dto.RemainingDays,
            dto.PriorServiceYears,
            dto.HasVerifiedDisability,
            dto.IsHazardousLocation,
            dto.CompanyPolicyDaysOverride,
            dto.EntitlementRuleApplied,
            dto.RequiresReview,
            dto.ReviewReason,
            dto.Notes,
            dto.LastUpdatedAt
        );
    }

    public static LeaveBalanceMovementModel ToModel(
        this LeaveBalanceMovement movement,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(movement);
        ArgumentNullException.ThrowIfNull(ids);

        return new LeaveBalanceMovementModel
        {
            Id = ids.Encrypt(movement.Id),
            LeaveBalanceId = ids.Encrypt(movement.LeaveBalanceId),
            StaffMemberId = ids.Encrypt(movement.StaffMemberId),
            MovementType = movement.MovementType,
            AmountDays = movement.AmountDays,
            BalanceAfter = movement.BalanceAfter,
            Reason = movement.Reason,
            ReferenceId = movement.ReferenceId.HasValue
                ? ids.Encrypt(movement.ReferenceId.Value)
                : null,
            IdempotencyKey = movement.IdempotencyKey,
            CreatedAt = movement.CreatedAt,
        };
    }

    public static LeaveBalanceMovementResponse ToResponse(
        this LeaveBalanceMovement movement,
        SecureIdMapper ids
    )
    {
        var dto = movement.ToModel(ids).ToMovementDto();
        return new LeaveBalanceMovementResponse(
            dto.Id,
            dto.LeaveBalanceId,
            dto.StaffMemberId,
            dto.MovementType,
            dto.AmountDays,
            dto.BalanceAfter,
            dto.Reason,
            dto.ReferenceId,
            dto.IdempotencyKey,
            dto.CreatedAt
        );
    }
}
