using System.Diagnostics;
using System.Diagnostics.Metrics;
using Core.Infrastructure.Observability;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// OpenTelemetry metrics for DataTransfer imports, exports, and reporting pipelines,
/// attached to <see cref="ScripeDiagnostics.Meter"/> with low-cardinality tags.
/// </summary>
public sealed class DataTransferMetrics
{
    private readonly Counter<long> _jobsTotal;
    private readonly Histogram<double> _durationMs;
    private readonly Counter<long> _rowsProcessed;
    private readonly Histogram<long> _artifactBytes;

    /// <summary>
    /// Initializes DataTransfer metric instruments on the central <see cref="ScripeDiagnostics.Meter"/>.
    /// </summary>
    public DataTransferMetrics()
        : this(ScripeDiagnostics.Meter) { }

    /// <summary>
    /// Initializes DataTransfer metric instruments on the supplied <see cref="Meter"/> (for isolated unit testing).
    /// </summary>
    internal DataTransferMetrics(Meter meter)
    {
        ArgumentNullException.ThrowIfNull(meter);

        _jobsTotal = meter.CreateCounter<long>(
            "scripe.data_transfer.jobs.total",
            "jobs",
            "Total number of completed DataTransfer import, export, and report executions"
        );
        _durationMs = meter.CreateHistogram<double>(
            "scripe.data_transfer.duration_ms",
            "ms",
            "Execution duration of DataTransfer import, export, and report operations in milliseconds"
        );
        _rowsProcessed = meter.CreateCounter<long>(
            "scripe.data_transfer.rows_processed",
            "rows",
            "Total number of data rows processed across DataTransfer pipelines"
        );
        _artifactBytes = meter.CreateHistogram<long>(
            "scripe.data_transfer.artifact_bytes",
            "bytes",
            "Generated artifact payload size in bytes"
        );
    }

    /// <summary>
    /// Records completion telemetry using strictly bounded, low-cardinality tags.
    /// </summary>
    public void RecordExecution(
        string kind,
        string format,
        string status,
        double durationMs,
        long rowsProcessed,
        long artifactBytes = 0
    )
    {
        var tags = new TagList
        {
            {
                "kind",
                string.IsNullOrWhiteSpace(kind) ? "unknown" : kind.Trim().ToLowerInvariant()
            },
            {
                "format",
                string.IsNullOrWhiteSpace(format) ? "unknown" : format.Trim().ToLowerInvariant()
            },
            {
                "status",
                string.IsNullOrWhiteSpace(status) ? "unknown" : status.Trim().ToLowerInvariant()
            },
        };

        _jobsTotal.Add(1, tags);
        _durationMs.Record(Math.Max(0, durationMs), tags);

        if (rowsProcessed > 0)
        {
            _rowsProcessed.Add(rowsProcessed, tags);
        }

        if (artifactBytes > 0)
        {
            _artifactBytes.Record(artifactBytes, tags);
        }
    }
}
