using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat JobGrade projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class JobGradeModel
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="JobGrade"/>.
/// </summary>
public sealed class JobGradeDto
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(JobGradeMaps), nameof(JobGradeMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(JobGradeMaps), nameof(JobGradeMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="JobGrade"/>.
/// </summary>
public sealed class JobGradeListDto
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(JobGradeMaps), nameof(JobGradeMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="JobGrade"/>.
/// </summary>
public static partial class JobGradeMaps
{
    [AstraGenerateMapping]
    public static partial JobGradeDto ToDto(this JobGradeModel model);

    [AstraGenerateMapping]
    public static partial JobGradeListDto ToListDto(this JobGradeModel model);

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static JobGradeModel ToModel(this JobGrade entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new JobGradeModel
        {
            Id = ids.Encrypt(entity.Id),
            Code = entity.Code,
            Label = entity.Label,
            Description = entity.Description,
            SortOrder = entity.SortOrder,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    public static JobGradeResponse ToResponse(this JobGrade entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new JobGradeResponse(
            dto.Id,
            dto.Code,
            dto.Label,
            dto.Description,
            dto.SortOrder,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    public static JobGradeListResponse ToListResponse(this JobGrade entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new JobGradeListResponse(
            dto.Id,
            dto.Code,
            dto.Label,
            dto.Description,
            dto.SortOrder,
            dto.IsActive,
            dto.CreatedAt
        );
    }
}
