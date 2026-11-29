namespace Analytics.Application.Mapping;

/// <summary>
/// Flat AnalyticsEvent projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class AnalyticsEventModel
{
    public string Id { get; set; } = string.Empty;
    public string EventName { get; set; } = string.Empty;
    public int SchemaVersion { get; set; } = 1;
    public string SourceModule { get; set; } = string.Empty;
    public string? SubjectEntityTypeKey { get; set; }
    public Guid? SubjectEntityId { get; set; }
    public Guid? ActorId { get; set; }
    public Guid? CorrelationId { get; set; }
    public decimal? Value { get; set; }
    public string? Unit { get; set; }
    public DateTime OccurredAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
