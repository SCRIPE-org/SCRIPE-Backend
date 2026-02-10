namespace Core.Application.DTOs;

/// <summary>
/// Aggregated data for professional audit export reports.
/// Contains raw data + computed analytics for charts and summaries.
/// </summary>
public sealed class AuditExportData
{
    // ─── Filter Metadata ──────────────────────────────────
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

    // ─── Raw Data ─────────────────────────────────────────
    public IReadOnlyList<AuditExportRow> Rows { get; init; } = [];

    // ─── Summary Statistics ───────────────────────────────
    public int TotalEvents { get; init; }
    public int SuccessCount { get; init; }
    public int FailureCount { get; init; }
    public double SuccessRate =>
        TotalEvents > 0 ? Math.Round(SuccessCount * 100.0 / TotalEvents, 1) : 0;
    public int UniqueUsers { get; init; }
    public int UniqueIPs { get; init; }
    public string? TopEventType { get; init; }
    public string? PeakHour { get; init; }

    // ─── Analytics ────────────────────────────────────────
    public IReadOnlyList<EventTypeDistribution> EventDistribution { get; init; } = [];
    public IReadOnlyList<DailyActivityPoint> DailyActivity { get; init; } = [];
    public IReadOnlyList<TopUserEntry> TopUsers { get; init; } = [];
    public IReadOnlyList<TopIPEntry> TopIPs { get; init; } = [];
    public IReadOnlyList<SecurityEventEntry> SecurityEvents { get; init; } = [];
}

public sealed record AuditExportRow(
    Guid Id,
    string EventType,
    string? HttpMethod,
    string? Endpoint,
    string? EntityType,
    string? EntityId,
    string? Username,
    bool IsAdmin,
    string? IpAddress,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime Timestamp,
    Guid? TenantId
);

public sealed record EventTypeDistribution(string EventType, int Count, double Percentage);

public sealed record DailyActivityPoint(DateTime Date, int Total, int Success, int Failure);

public sealed record TopUserEntry(string Username, int EventCount, int FailureCount);

public sealed record TopIPEntry(
    string IpAddress,
    int EventCount,
    int FailureCount,
    string? LastUsername
);

public sealed record SecurityEventEntry(string EventType, int Count, DateTime? LastOccurrence);

/// <summary>
/// Result of export generation.
/// </summary>
public sealed record ExportResult(byte[] Data, string ContentType, string FileName);
