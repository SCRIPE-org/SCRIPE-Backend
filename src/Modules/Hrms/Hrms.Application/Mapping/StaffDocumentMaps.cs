using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat StaffDocument projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class StaffDocumentModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string DocumentMediaId { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public long? FileSize { get; set; }
    public string? MimeType { get; set; }
    public DateTime? IssueDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public bool IsConfidential { get; set; }
    public string? Notes { get; set; }
    public bool IsExpired { get; set; }
    public bool ExpiringSoon { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="StaffDocument"/>.
/// </summary>
public sealed class StaffDocumentDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string DocumentMediaId { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public long? FileSize { get; set; }
    public string? MimeType { get; set; }

    [AstraValueConverter(
        typeof(StaffDocumentMaps),
        nameof(StaffDocumentMaps.IdentityNullableDateTime)
    )]
    public DateTime? IssueDate { get; set; }

    [AstraValueConverter(
        typeof(StaffDocumentMaps),
        nameof(StaffDocumentMaps.IdentityNullableDateTime)
    )]
    public DateTime? ExpiryDate { get; set; }

    public bool IsConfidential { get; set; }
    public string? Notes { get; set; }
    public bool IsExpired { get; set; }
    public bool ExpiringSoon { get; set; }

    [AstraValueConverter(typeof(StaffDocumentMaps), nameof(StaffDocumentMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="StaffDocument"/>.
/// </summary>
public static partial class StaffDocumentMaps
{
    [AstraGenerateMapping]
    public static partial StaffDocumentDto ToDto(this StaffDocumentModel model);

    public static Guid? IdentityNullableGuid(Guid? value) => value;

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static StaffDocumentModel ToModel(this StaffDocument entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new StaffDocumentModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = ids.Encrypt(entity.StaffMemberId),
            DocumentType = entity.DocumentType.ToString(),
            Title = entity.Title,
            DocumentMediaId = entity.DocumentMediaId,
            FileName = entity.FileName,
            FileSize = entity.FileSize,
            MimeType = entity.MimeType,
            IssueDate = entity.IssueDate,
            ExpiryDate = entity.ExpiryDate,
            IsConfidential = entity.IsConfidential,
            Notes = entity.Notes,
            IsExpired = entity.IsExpired,
            ExpiringSoon = entity.ExpiringSoon,
            CreatedAt = entity.CreatedAt,
        };
    }

    public static StaffDocumentResponse ToResponse(this StaffDocument entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new StaffDocumentResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.DocumentType,
            dto.Title,
            dto.DocumentMediaId,
            dto.FileName,
            dto.FileSize,
            dto.MimeType,
            dto.IssueDate,
            dto.ExpiryDate,
            dto.IsConfidential,
            dto.Notes,
            dto.IsExpired,
            dto.ExpiringSoon,
            dto.CreatedAt
        );
    }
}
