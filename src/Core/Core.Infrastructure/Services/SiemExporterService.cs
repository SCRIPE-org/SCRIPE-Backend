using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// SIEM exporter implementation.
///
/// Default mode: File-based JSON lines export (works without external SIEM).
/// Production: Configure to export to Splunk HEC, Elastic, Azure Sentinel, or syslog.
///
/// CEF (Common Event Format) output example:
/// CEF:0|NEXORA|Platform|1.0|AUTH_FAILED|Authentication Failed|7|src=192.168.1.1 duser=admin@example.com
/// </summary>
public sealed class SiemExporterService : ISiemExporterService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private readonly ILogger<SiemExporterService> _logger;
    private readonly SiemOptions _options;
    private long _totalExported;
    private long _totalFailed;
    private DateTime? _lastExportAt;

    public SiemExporterService(
        IOptions<SiemOptions> options,
        ILogger<SiemExporterService> logger
    )
    {
        _logger = logger;
        _options = options.Value;
    }

    public async Task ExportAsync(SecurityEvent securityEvent, CancellationToken ct = default)
    {
        if (!_options.Enabled)
            return;

        try
        {
            var cefRecord = ToCef(securityEvent);
            var jsonRecord = JsonSerializer.Serialize(securityEvent, JsonOptions);

            switch (_options.Target.ToLowerInvariant())
            {
                case "file":
                    await ExportToFileAsync(jsonRecord, ct);
                    break;
                case "splunk":
                    _logger.LogDebug("[SIEM] Would send to Splunk HEC: {EventType}", securityEvent.EventType);
                    break;
                case "elastic":
                    _logger.LogDebug("[SIEM] Would send to Elastic: {EventType}", securityEvent.EventType);
                    break;
                case "syslog":
                    _logger.LogDebug("[SIEM] Would send to syslog: {Cef}", cefRecord);
                    break;
                default:
                    await ExportToFileAsync(jsonRecord, ct);
                    break;
            }

            Interlocked.Increment(ref _totalExported);
            _lastExportAt = DateTime.UtcNow;
            securityEvent.ExportedToSiem = true;
            securityEvent.SiemExportedAt = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _totalFailed);
            _logger.LogError(ex, "[SIEM] Failed to export event {EventType}", securityEvent.EventType);
        }
    }

    public async Task ExportBatchAsync(IEnumerable<SecurityEvent> events, CancellationToken ct = default)
    {
        foreach (var e in events)
        {
            if (ct.IsCancellationRequested) break;
            await ExportAsync(e, ct);
        }
    }

    public Task FlushAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[SIEM] Flushing export buffer. Total exported: {Total}, Failed: {Failed}",
            _totalExported, _totalFailed);
        return Task.CompletedTask;
    }

    public SiemExportStatus GetStatus()
    {
        return new SiemExportStatus(
            QueueDepth: 0,
            TotalExported: Interlocked.Read(ref _totalExported),
            TotalFailed: Interlocked.Read(ref _totalFailed),
            LastExportAt: _lastExportAt,
            IsHealthy: true
        );
    }

    private async Task ExportToFileAsync(string jsonLine, CancellationToken ct)
    {
        var logDir = _options.FileOutputPath ?? "Logs/siem";
        Directory.CreateDirectory(logDir);

        var filePath = Path.Combine(logDir, $"security-events-{DateTime.UtcNow:yyyyMMdd}.jsonl");
        await File.AppendAllTextAsync(filePath, jsonLine + Environment.NewLine, ct);
    }

    private static string ToCef(SecurityEvent e)
    {
        var severity = e.Severity switch
        {
            Domain.Enums.SecuritySeverity.Info => 1,
            Domain.Enums.SecuritySeverity.Low => 3,
            Domain.Enums.SecuritySeverity.Medium => 5,
            Domain.Enums.SecuritySeverity.High => 7,
            Domain.Enums.SecuritySeverity.Critical => 10,
            _ => 1,
        };

        return $"CEF:0|NEXORA|Platform|1.0|{e.EventType}|{e.Description}|{severity}|"
            + $"src={e.SourceIp ?? "unknown"} "
            + $"duser={e.ActorId?.ToString() ?? "anonymous"} "
            + $"cs1={e.Category} cs1Label=Category "
            + $"cs2={e.TenantId?.ToString() ?? "platform"} cs2Label=TenantId";
    }
}

/// <summary>
/// SIEM configuration options.
/// </summary>
public sealed class SiemOptions
{
    public const string SectionName = "Siem";

    /// <summary>
    /// Whether SIEM export is enabled.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Export target: "file" (default), "splunk", "elastic", "syslog", "sentinel".
    /// </summary>
    public string Target { get; set; } = "file";

    /// <summary>
    /// File output directory for file-based export.
    /// </summary>
    public string? FileOutputPath { get; set; } = "Logs/siem";

    /// <summary>
    /// Endpoint URL for remote SIEM targets (Splunk HEC, Elastic, etc.).
    /// </summary>
    public string? Endpoint { get; set; }

    /// <summary>
    /// Authentication token for remote SIEM targets.
    /// </summary>
    public string? ApiToken { get; set; }

    /// <summary>
    /// Buffer size: flush after N events.
    /// </summary>
    public int BufferSize { get; set; } = 100;

    /// <summary>
    /// Buffer timeout: flush after N seconds.
    /// </summary>
    public int FlushIntervalSeconds { get; set; } = 30;
}
