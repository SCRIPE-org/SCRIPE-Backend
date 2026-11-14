using Analytics.Application.DTOs;
using Analytics.Domain.Entities;
using AstraFlow.Mapper;

namespace Analytics.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="AnalyticsEvent"/> using AstraFlow 2.3.0 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class AnalyticsEventMaps
{
    /// <summary>
    /// Maps an <see cref="AnalyticsEventModel"/> to an <see cref="AnalyticsEventDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial AnalyticsEventDto ToDto(this AnalyticsEventModel model);

    /// <summary>Identity converter for nullable <see cref="Guid"/> properties.</summary>
    public static Guid? IdentityNullableGuid(Guid? value) => value;

    /// <summary>Identity converter for nullable <see cref="decimal"/> properties.</summary>
    public static decimal? IdentityNullableDecimal(decimal? value) => value;

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Converts a domain <see cref="AnalyticsEvent"/> entity into a flat <see cref="AnalyticsEventModel"/>.
    /// </summary>
    public static AnalyticsEventModel ToModel(
        this AnalyticsEvent entity,
        SecureIdMapper? ids = null
    )
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new AnalyticsEventModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            EventName = entity.EventName,
            SchemaVersion = entity.SchemaVersion,
            SourceModule = entity.SourceModule,
            SubjectEntityTypeKey = entity.SubjectEntityTypeKey,
            SubjectEntityId = entity.SubjectEntityId,
            ActorId = entity.ActorId,
            CorrelationId = entity.CorrelationId,
            Value = entity.Value,
            Unit = entity.Unit,
            OccurredAt = entity.OccurredAt,
            CreatedAt = entity.CreatedAt,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="AnalyticsEvent"/> directly to an <see cref="AnalyticsEventDto"/> via <see cref="ToModel"/> and <see cref="ToDto"/>.
    /// </summary>
    public static AnalyticsEventDto ToAnalyticsEventDto(
        this AnalyticsEvent entity,
        SecureIdMapper? ids = null
    ) => entity.ToModel(ids).ToDto();

    /// <summary>
    /// Maps a domain <see cref="AnalyticsEvent"/> to the immutable <see cref="AnalyticsEventResponse"/> via the compile-time <see cref="ToDto"/> pipeline.
    /// </summary>
    public static AnalyticsEventResponse ToResponse(this AnalyticsEvent entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToAnalyticsEventDto(ids);

        return new AnalyticsEventResponse(
            dto.Id,
            dto.EventName,
            dto.SchemaVersion,
            dto.SourceModule,
            dto.SubjectEntityTypeKey,
            dto.SubjectEntityId,
            dto.ActorId,
            dto.CorrelationId,
            dto.Value,
            dto.Unit,
            dto.OccurredAt,
            dto.CreatedAt
        );
    }
}
