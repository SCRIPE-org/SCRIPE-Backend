namespace Core.Application.DTOs;

/// <summary>
/// Aggregated data for professional audit export reports.
/// Contains raw data + computed analytics for charts and summaries.
/// </summary>
public sealed class AuditExportData
{
    // â”€â”€â”€ Filter Metadata â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public string? FilterEventType { get; init; }
    public string? FilterUsername { get; init; }
    public string? FilterEntityType { get; init; }
    public string? FilterSearch { get; init; }
    public DateTime? FilterDateFrom { get; init; }
    public DateTime? FilterDateTo { get; init; }
    public bool? FilterIsSuccess { get; init; }
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
    public string? GeneratedBy { get; init; }
    public string? TenantName { get; init; }

    // â”€â”€â”€ Raw Data â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public IReadOnlyList<AuditExportRow> Rows { get; init; } = [];

    // â”€â”€â”€ Summary Statistics â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public int TotalEvents { get; init; }
    public int SuccessCount { get; init; }
    public int FailureCount { get; init; }
    public double SuccessRate =>
        TotalEvents > 0 ? Math.Round(SuccessCount * 100.0 / TotalEvents, 1) : 0;
    public int UniqueUsers { get; init; }
    public int UniqueIPs { get; init; }
    public string? TopEventType { get; init; }
    public string? PeakHour { get; init; }

    // â”€â”€â”€ Analytics â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public IReadOnlyList<EventTypeDistribution> EventDistribution { get; init; } = [];
    public IReadOnlyList<DailyActivityPoint> DailyActivity { get; init; } = [];
    public IReadOnlyList<TopUserEntry> TopUsers { get; init; } = [];
    public IReadOnlyList<TopIPEntry> TopIPs { get; init; } = [];
    public IReadOnlyList<SecurityEventEntry> SecurityEvents { get; init; } = [];
}

/// <summary>
/// Represents the AuditExportRow type.
/// </summary>
public sealed record AuditExportRow(
    Guid Id,
    string EventType,
    string? HttpMethod,
    string? Endpoint,
    string? EntityType,
    string? EntityId,
    string? Username,
    bool IsOperationalUser,
    string? IpAddress,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime Timestamp,
    Guid? TenantId
);

/// <summary>
/// Represents the EventTypeDistribution type.
/// </summary>
public sealed record EventTypeDistribution(string EventType, int Count, double Percentage);

/// <summary>
/// Represents the DailyActivityPoint type.
/// </summary>
public sealed record DailyActivityPoint(DateTime Date, int Total, int Success, int Failure);

/// <summary>
/// Represents the TopUserEntry type.
/// </summary>
public sealed record TopUserEntry(string Username, int EventCount, int FailureCount);

/// <summary>
/// Represents the TopIPEntry type.
/// </summary>
public sealed record TopIPEntry(
    string IpAddress,
    int EventCount,
    int FailureCount,
    string? LastUsername
);

/// <summary>
/// Represents the SecurityEventEntry type.
/// </summary>
public sealed record SecurityEventEntry(string EventType, int Count, DateTime? LastOccurrence);

/// <summary>
/// Result of export generation.
/// </summary>
public sealed record ExportResult(byte[] Data, string ContentType, string FileName);
