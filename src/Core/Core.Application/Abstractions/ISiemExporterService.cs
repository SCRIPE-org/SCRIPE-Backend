using Core.Domain.Entities;

namespace Core.Application.Abstractions;

/// <summary>
/// SIEM (Security Information and Event Management) export service.
/// Exports security events in standard formats (CEF, JSON) to external SIEM systems.
///
/// Supported targets:
/// - Splunk (HEC endpoint)
/// - Elastic SIEM (Elasticsearch bulk API)
/// - Azure Sentinel (Log Analytics workspace)
/// - Generic syslog (RFC 5424)
/// - File-based (JSON lines for offline analysis)
/// </summary>
public interface ISiemExporterService
{
    /// <summary>
    /// Export a single security event to the configured SIEM target(s).
    /// </summary>
    Task ExportAsync(SecurityEvent securityEvent, CancellationToken ct = default);

    /// <summary>
    /// Batch export multiple security events.
    /// Implements buffering: events are queued and flushed every N seconds or N events.
    /// </summary>
    Task ExportBatchAsync(IEnumerable<SecurityEvent> events, CancellationToken ct = default);

    /// <summary>
    /// Flush any buffered events immediately.
    /// Called during graceful shutdown.
    /// </summary>
    Task FlushAsync(CancellationToken ct = default);

    /// <summary>
    /// Get the current export queue depth and health status.
    /// </summary>
    SiemExportStatus GetStatus();
}

/// <summary>
/// SIEM exporter health status.
/// </summary>
public sealed record SiemExportStatus(
    int QueueDepth,
    long TotalExported,
    long TotalFailed,
    DateTime? LastExportAt,
    bool IsHealthy
);
