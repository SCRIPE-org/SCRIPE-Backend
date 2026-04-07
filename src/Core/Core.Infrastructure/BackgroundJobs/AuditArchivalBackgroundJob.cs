using Core.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Manages audit log archival with hot/warm/cold tiering.
///
/// Hot  (0-90 days)  → Primary DB table (fast queries, full indexing)
/// Warm (90d-1 year) → Archive table (compressed, limited indexing)
/// Cold (1-7 years)  → Blob/file storage (compliance retention)
///
/// Runs daily at 3:30 AM UTC after the regular backup job.
/// </summary>
public sealed class AuditArchivalBackgroundJob : RecurringJobBase
{
    private readonly IAuditLogRepository _auditRepository;
    private readonly IConfiguration _configuration;

    public AuditArchivalBackgroundJob(
        IAuditLogRepository auditRepository,
        IConfiguration configuration,
        ILogger<AuditArchivalBackgroundJob> logger
    )
        : base(logger)
    {
        _auditRepository = auditRepository;
        _configuration = configuration;
    }

    public override string JobId => "nexora-audit-archival";

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        var hotRetentionDays = _configuration.GetValue("AuditArchival:HotRetentionDays", 90);
        var warmRetentionDays = _configuration.GetValue(
            "AuditArchival:WarmRetentionDays",
            365
        );
        var coldRetentionYears = _configuration.GetValue(
            "AuditArchival:ColdRetentionYears",
            7
        );

        Logger.LogInformation(
            "[AuditArchival] Starting tiered archival: Hot={HotDays}d, Warm={WarmDays}d, Cold={ColdYears}y",
            hotRetentionDays,
            warmRetentionDays,
            coldRetentionYears
        );

        // ── Step 1: Hot → Warm (move records older than 90 days to archive table) ──
        var hotCutoff = DateTime.UtcNow.AddDays(-hotRetentionDays);
        var hotToWarmCount = await _auditRepository.ArchiveOldRecordsAsync(
            hotCutoff,
            1, // Warm tier
            ct
        );

        Logger.LogInformation(
            "[AuditArchival] Hot → Warm: archived {Count} records older than {Cutoff:yyyy-MM-dd}",
            hotToWarmCount,
            hotCutoff
        );

        // ── Step 2: Warm → Cold (move records older than 1 year to cold storage) ──
        var warmCutoff = DateTime.UtcNow.AddDays(-warmRetentionDays);
        var warmToColdCount = await _auditRepository.ArchiveOldRecordsAsync(
            warmCutoff,
            2, // Cold tier
            ct
        );

        Logger.LogInformation(
            "[AuditArchival] Warm → Cold: archived {Count} records older than {Cutoff:yyyy-MM-dd}",
            warmToColdCount,
            warmCutoff
        );

        // ── Step 3: Purge expired cold records (beyond retention) ──
        var coldCutoff = DateTime.UtcNow.AddYears(-coldRetentionYears);
        var purgedCount = await _auditRepository.PurgeExpiredArchivesAsync(coldCutoff, ct);

        Logger.LogInformation(
            "[AuditArchival] Purged {Count} expired cold records older than {Cutoff:yyyy-MM-dd}",
            purgedCount,
            coldCutoff
        );
    }
}

/// <summary>
/// Tier classification for audit log archival.
/// </summary>
public enum AuditArchivalTier
{
    /// <summary>Active data — primary tables, full indexing.</summary>
    Hot = 0,

    /// <summary>Recent history — archive tables, compressed.</summary>
    Warm = 1,

    /// <summary>Compliance storage — blob/cold storage.</summary>
    Cold = 2,
}
