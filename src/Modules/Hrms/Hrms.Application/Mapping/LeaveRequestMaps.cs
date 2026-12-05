using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat LeaveRequest projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class LeaveRequestModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string LeaveTypeId { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal TotalDays { get; set; }
    public LeaveRequestStatus Status { get; set; }
    public bool HasAttachment { get; set; }
    public string? Reason { get; set; }
    public string? AttachmentMediaId { get; set; }
    public string? AttachmentFileName { get; set; }
    public string? DecisionByUserId { get; set; }
    public DateTime? DecisionAt { get; set; }
    public string? DecisionReason { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelledByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="LeaveRequest"/>.
/// </summary>
public sealed class LeaveRequestDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string LeaveTypeId { get; set; } = string.Empty;

    [AstraValueConverter(typeof(LeaveRequestMaps), nameof(LeaveRequestMaps.IdentityDateOnly))]
    public DateOnly StartDate { get; set; }

    [AstraValueConverter(typeof(LeaveRequestMaps), nameof(LeaveRequestMaps.IdentityDateOnly))]
    public DateOnly EndDate { get; set; }

    public decimal TotalDays { get; set; }

    [AstraValueConverter(typeof(LeaveRequestMaps), nameof(LeaveRequestMaps.IdentityStatus))]
    public LeaveRequestStatus Status { get; set; }

    public bool HasAttachment { get; set; }
    public string? Reason { get; set; }
    public string? AttachmentMediaId { get; set; }
    public string? AttachmentFileName { get; set; }
    public string? DecisionByUserId { get; set; }

    [AstraValueConverter(
        typeof(LeaveRequestMaps),
        nameof(LeaveRequestMaps.IdentityNullableDateTime)
    )]
    public DateTime? DecisionAt { get; set; }

    public string? DecisionReason { get; set; }
    public string? CancellationReason { get; set; }

    [AstraValueConverter(
        typeof(LeaveRequestMaps),
        nameof(LeaveRequestMaps.IdentityNullableDateTime)
    )]
    public DateTime? CancelledAt { get; set; }

    public string? CancelledByUserId { get; set; }

    [AstraValueConverter(typeof(LeaveRequestMaps), nameof(LeaveRequestMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="LeaveRequest"/>.
/// </summary>
public static partial class LeaveRequestMaps
{
    [AstraGenerateMapping]
    public static partial LeaveRequestDto ToDto(this LeaveRequestModel model);

    public static DateOnly IdentityDateOnly(DateOnly value) => value;

    public static LeaveRequestStatus IdentityStatus(LeaveRequestStatus value) => value;

    public static Guid? IdentityNullableGuid(Guid? value) => value;

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static LeaveRequestModel ToModel(this LeaveRequest entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new LeaveRequestModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = ids.Encrypt(entity.StaffMemberId),
            LeaveTypeId = ids.Encrypt(entity.LeaveTypeId),
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            TotalDays = entity.TotalDays,
            Status = entity.Status,
            HasAttachment =
                !string.IsNullOrWhiteSpace(entity.AttachmentMediaId)
                || !string.IsNullOrWhiteSpace(entity.AttachmentFileName),
            Reason = entity.Reason,
            AttachmentMediaId = entity.AttachmentMediaId,
            AttachmentFileName = entity.AttachmentFileName,
            DecisionByUserId = entity.DecisionByUserId,
            DecisionAt = entity.DecisionAt,
            DecisionReason = entity.DecisionReason,
            CancellationReason = entity.CancellationReason,
            CancelledAt = entity.CancelledAt,
            CancelledByUserId = entity.CancelledByUserId,
            CreatedAt = entity.CreatedAt,
        };
    }

    public static LeaveRequestResponse ToResponse(this LeaveRequest entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new LeaveRequestResponse(
            dto.Id,
            dto.StaffMemberId,
            string.Empty,
            string.Empty,
            null,
            null,
            dto.LeaveTypeId,
            string.Empty,
            string.Empty,
            string.Empty,
            LeaveCategory.Annual,
            true,
            dto.StartDate,
            dto.EndDate,
            dto.TotalDays,
            dto.Status,
            dto.Reason,
            dto.AttachmentMediaId,
            dto.AttachmentFileName,
            dto.DecisionByUserId,
            dto.DecisionAt,
            dto.DecisionReason,
            dto.CancellationReason,
            dto.CancelledAt,
            dto.CancelledByUserId,
            dto.CreatedAt
        );
    }

    public static LeaveRequestListResponse ToListResponse(
        this LeaveRequest entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new LeaveRequestListResponse(
            dto.Id,
            dto.StaffMemberId,
            string.Empty,
            string.Empty,
            null,
            null,
            dto.LeaveTypeId,
            string.Empty,
            string.Empty,
            string.Empty,
            LeaveCategory.Annual,
            true,
            dto.StartDate,
            dto.EndDate,
            dto.TotalDays,
            dto.Status,
            dto.HasAttachment,
            dto.CreatedAt
        );
    }
}
