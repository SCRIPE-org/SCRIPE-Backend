using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.BackgroundJobs;

/// <summary>
/// Ages audit records into the cold tier and purges cold records past final retention — finding F-3.
///
/// WHY THIS DID NOT EXIST
/// ----------------------
/// <c>IAuditLogRepository.ArchiveOldRecordsAsync</c> and
/// <c>IAuditLogRepository.PurgeExpiredArchivesAsync</c> were both declared and implemented, and
/// <b>neither had a single caller anywhere in <c>src/</c></b>. The archival tier existed entirely on
/// paper: nothing aged records into it and nothing ever removed them. A seeded <c>AuditLogs</c>
/// retention policy was therefore decorative, and audit rows accumulated without bound — including
/// the <c>OldValues</c>/<c>NewValues</c> payloads of every custom-field value ever written, which is
/// the accidental plaintext value history recorded alongside this finding.
///
/// WHY IT LIVES IN IDENTITY
/// ------------------------
/// <c>IAuditLogRepository</c> depends on <c>IAuditDbContext</c>, which exactly one class implements
/// and which only Identity registers — <c>Core.Infrastructure/DependencyInjection.cs</c> says so in
/// its own comment. A Core-hosted job would be unresolvable. Identity hosts the audit store, so
/// Identity owns its lifecycle.
///
/// ORDER MATTERS, AND IS NOT INTERCHANGEABLE
/// -----------------------------------------
/// Archive first, then purge. The purge only removes rows already tagged with cold tier (2), so
/// running it first would find nothing on a fresh deployment and the pass would look successful while
/// achieving nothing — the same shape as the retention defects found alongside this one.
///
/// BOTH REPOSITORY METHODS ARE BATCHED (10,000 and 5,000 rows), so a single nightly pass does not
/// necessarily drain the backlog. That is deliberate on their part and left as-is: draining in one
/// pass would hold a long transaction over the busiest table in the product. The job logs what it
/// moved so an operator can see a backlog that is not shrinking.
/// </summary>
[JobOwnership("Identity")]
public class AuditArchivalJob(
    IAuditLogRepository auditLogs,
    IConfiguration configuration,
    ILogger<AuditArchivalJob> logger
) : IAutoRegisteredJob
{
    /// <inheritdoc />
    public string JobId => "identity-audit-archival";

    /// <summary>03:00 daily — after the outbox cleanup (00:05) and the retention job (02:00), so a
    /// record anonymized by retention is archived in its anonymized form rather than its original.</summary>
    public string CronExpression => "0 3 * * *";

    /// <summary>The cold tier, matching the value <c>PurgeExpiredArchivesAsync</c> filters on.</summary>
    private const int ColdTier = 2;

    private const int DefaultArchiveAfterDays = 90;
    private const int DefaultPurgeAfterDays = 730;

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var archiveAfterDays = configuration.GetValue(
            "Audit:ArchiveAfterDays",
            DefaultArchiveAfterDays
        );
        var purgeAfterDays = configuration.GetValue("Audit:PurgeAfterDays", DefaultPurgeAfterDays);

        // Refused rather than clamped. A purge window shorter than the archive window would delete
        // records the archive pass has not yet tagged, making the effective retention silently
        // shorter than either setting says -- and a misconfiguration that quietly destroys audit
        // history early is worse than a job that declines to run and says why.
        if (purgeAfterDays <= archiveAfterDays)
        {
            logger.LogError(
                "[{JobId}] Refusing to run: Audit:PurgeAfterDays ({Purge}) must be greater than "
                    + "Audit:ArchiveAfterDays ({Archive}), or the purge would remove records the archive "
                    + "pass has not tagged yet.",
                JobId,
                purgeAfterDays,
                archiveAfterDays
            );
            return;
        }

        var now = DateTime.UtcNow;

        var archived = await auditLogs.ArchiveOldRecordsAsync(
            now.AddDays(-archiveAfterDays),
            ColdTier,
            ct
        );

        var purged = await auditLogs.PurgeExpiredArchivesAsync(now.AddDays(-purgeAfterDays), ct);

        // Logged unconditionally, including the zero case. A job whose only output is "I did
        // something" cannot be distinguished from one that never ran, and this pair of methods went
        // uncalled for long enough that silence is not a safe default here.
        logger.LogInformation(
            "[{JobId}] Archived {Archived} audit records older than {ArchiveDays}d to tier {Tier}; "
                + "purged {Purged} cold records older than {PurgeDays}d.",
            JobId,
            archived,
            archiveAfterDays,
            ColdTier,
            purged,
            purgeAfterDays
        );
    }
}
