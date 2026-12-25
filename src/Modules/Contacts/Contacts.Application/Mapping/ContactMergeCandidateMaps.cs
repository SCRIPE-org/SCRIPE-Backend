using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Domain.Entities;

namespace Contacts.Application.Mapping;

/// <summary>
/// Flat ContactMergeCandidate projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class MergeCandidateModel
{
    public string Id { get; set; } = string.Empty;
    public string PrimaryContactId { get; set; } = string.Empty;
    public string DuplicateContactId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal MatchScore { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="ContactMergeCandidate"/> records.
/// </summary>
public sealed class MergeCandidateDto
{
    public string Id { get; set; } = string.Empty;
    public string PrimaryContactId { get; set; } = string.Empty;
    public string DuplicateContactId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    [AstraValueConverter(typeof(MergeCandidateMaps), nameof(MergeCandidateMaps.IdentityDecimal))]
    public decimal MatchScore { get; set; }

    public string? Reason { get; set; }

    [AstraValueConverter(typeof(MergeCandidateMaps), nameof(MergeCandidateMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(MergeCandidateMaps),
        nameof(MergeCandidateMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="ContactMergeCandidate"/> records.
/// </summary>
public sealed class MergeCandidateListDto
{
    public string Id { get; set; } = string.Empty;
    public string PrimaryContactId { get; set; } = string.Empty;
    public string DuplicateContactId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    [AstraValueConverter(typeof(MergeCandidateMaps), nameof(MergeCandidateMaps.IdentityDecimal))]
    public decimal MatchScore { get; set; }

    public string? Reason { get; set; }

    [AstraValueConverter(typeof(MergeCandidateMaps), nameof(MergeCandidateMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="ContactMergeCandidate"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class MergeCandidateMaps
{
    /// <summary>Maps a <see cref="MergeCandidateModel"/> to a <see cref="MergeCandidateDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial MergeCandidateDto ToDto(this MergeCandidateModel model);

    /// <summary>Maps a <see cref="MergeCandidateModel"/> to a <see cref="MergeCandidateListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial MergeCandidateListDto ToListDto(this MergeCandidateModel model);

    /// <summary>Identity converter for <see cref="decimal"/>.</summary>
    public static decimal IdentityDecimal(decimal value) => value;

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="ContactMergeCandidate"/> entity into a flat <see cref="MergeCandidateModel"/>.</summary>
    public static MergeCandidateModel ToModel(this ContactMergeCandidate entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new MergeCandidateModel
        {
            Id = ids.Encrypt(entity.Id),
            PrimaryContactId = ids.Encrypt(entity.PrimaryContactId),
            DuplicateContactId = ids.Encrypt(entity.DuplicateContactId),
            Status = entity.Status.ToString(),
            MatchScore = entity.MatchScore,
            Reason = entity.Reason,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="ContactMergeCandidate"/> entity to <see cref="MergeCandidateResponse"/> via <see cref="ToDto"/>.</summary>
    public static MergeCandidateResponse ToResponse(this ContactMergeCandidate entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new MergeCandidateResponse(
            dto.Id,
            dto.PrimaryContactId,
            dto.DuplicateContactId,
            dto.Status,
            dto.MatchScore,
            dto.Reason,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="ContactMergeCandidate"/> entity to <see cref="MergeCandidateListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static MergeCandidateListResponse ToListResponse(
        this ContactMergeCandidate entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new MergeCandidateListResponse(
            dto.Id,
            dto.PrimaryContactId,
            dto.DuplicateContactId,
            dto.Status,
            dto.MatchScore,
            dto.Reason,
            dto.CreatedAt
        );
    }
}
