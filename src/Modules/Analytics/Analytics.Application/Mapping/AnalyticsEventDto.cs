using AstraFlow.Mapper;

namespace Analytics.Application.Mapping;

/// <summary>
/// Source-generated DTO projection for <see cref="Domain.Entities.AnalyticsEvent"/> records.
/// Uses explicit <see cref="AstraValueConverterAttribute"/> identity converters for non-string value types per AFM001.
/// </summary>
public class AnalyticsEventDto
{
    public string Id { get; set; } = string.Empty;
    public string EventName { get; set; } = string.Empty;
    public int SchemaVersion { get; set; }
    public string SourceModule { get; set; } = string.Empty;
    public string? SubjectEntityTypeKey { get; set; }

    [AstraValueConverter(
        typeof(AnalyticsEventMaps),
        nameof(AnalyticsEventMaps.IdentityNullableGuid)
    )]
    public Guid? SubjectEntityId { get; set; }

    [AstraValueConverter(
        typeof(AnalyticsEventMaps),
        nameof(AnalyticsEventMaps.IdentityNullableGuid)
    )]
    public Guid? ActorId { get; set; }

    [AstraValueConverter(
        typeof(AnalyticsEventMaps),
        nameof(AnalyticsEventMaps.IdentityNullableGuid)
    )]
    public Guid? CorrelationId { get; set; }

    [AstraValueConverter(
        typeof(AnalyticsEventMaps),
        nameof(AnalyticsEventMaps.IdentityNullableDecimal)
    )]
    public decimal? Value { get; set; }

    public string? Unit { get; set; }

    [AstraValueConverter(typeof(AnalyticsEventMaps), nameof(AnalyticsEventMaps.IdentityDateTime))]
    public DateTime OccurredAt { get; set; }

    [AstraValueConverter(typeof(AnalyticsEventMaps), nameof(AnalyticsEventMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}
