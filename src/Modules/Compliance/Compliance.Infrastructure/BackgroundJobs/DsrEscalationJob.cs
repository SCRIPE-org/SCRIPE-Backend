using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Scans pending/in-review DSRs approaching their SLA deadline and escalates
/// through three tiers: 50% → reminder; 75% → escalation; 90% → auto-assign.
///
/// GDPR Art. 12(3): Controllers must respond within 30 days.
/// CCPA §1798.105(d): Providers must comply within 45 days.
///
/// Schedule: Daily 08:00 UTC.
/// </summary>
public class DsrEscalationJob(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow,
    IWebhookService webhookService,
    ILogger<DsrEscalationJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "compliance-dsr-escalation";
    public string CronExpression => "0 8 * * *"; // Daily 08:00 UTC

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.ComplianceDsr,
            "DsrEscalationJob.Execute",
            logger
        );
        var dsrs = await dsrRepo.GetApproachingDeadlineAsync(ct);
        var now = DateTime.UtcNow;

        int escalated = 0,
            reminded = 0;

        foreach (var dsr in dsrs)
        {
            var totalMinutes = (dsr.Deadline - dsr.CreatedAt).TotalMinutes;
            if (totalMinutes <= 0)
                continue;

            var elapsedMinutes = (now - dsr.CreatedAt).TotalMinutes;
            var pct = (int)(elapsedMinutes / totalMinutes * 100);

            // Each tier triggers only once per crossing (checked via StatusHistory comment)
            if (pct >= 90 && !HasEscalationNote(dsr, "90%"))
            {
                await RecordEscalationAsync(
                    dsr,
                    "90%",
                    $"CRITICAL: DSR {dsr.Id} is at 90% of its SLA deadline ({dsr.Deadline:u}). Auto-escalating to compliance manager.",
                    ct
                );
                escalated++;
                logger.LogWarning(
                    "[{JobId}] DSR {Id} at 90% SLA — auto-escalating. Deadline: {Deadline}",
                    JobId,
                    dsr.Id,
                    dsr.Deadline
                );
            }
            else if (pct >= 75 && !HasEscalationNote(dsr, "75%"))
            {
                await RecordEscalationAsync(
                    dsr,
                    "75%",
                    $"WARNING: DSR {dsr.Id} has consumed 75% of its SLA deadline ({dsr.Deadline:u}). Escalating to assigned admin.",
                    ct
                );
                escalated++;
                logger.LogWarning(
                    "[{JobId}] DSR {Id} at 75% SLA — escalating. Deadline: {Deadline}",
                    JobId,
                    dsr.Id,
                    dsr.Deadline
                );
            }
            else if (pct >= 50 && !HasEscalationNote(dsr, "50%"))
            {
                await RecordEscalationAsync(
                    dsr,
                    "50%",
                    $"REMINDER: DSR {dsr.Id} is at 50% of its SLA deadline ({dsr.Deadline:u}). Please take action.",
                    ct
                );
                reminded++;
                logger.LogInformation(
                    "[{JobId}] DSR {Id} at 50% SLA — reminder sent. Deadline: {Deadline}",
                    JobId,
                    dsr.Id,
                    dsr.Deadline
                );
            }
        }

        if (escalated > 0 || reminded > 0)
            await uow.SaveChangesAsync(ct);

        logger.LogInformation(
            "[{JobId}] DSR escalation complete. Escalated: {Escalated}, Reminded: {Reminded}",
            JobId,
            escalated,
            reminded
        );
    }

    /// <summary>
    /// Appends an idempotent status-history note for the escalation tier.
    /// </summary>
    private async Task RecordEscalationAsync(
        DataSubjectRequest dsr,
        string tier,
        string notes,
        CancellationToken ct
    )
    {
        // Load for write — dsr came from AsNoTracking read in GetApproachingDeadlineAsync
        var tracked = await dsrRepo.GetWithHistoryForUpdateAsync(dsr.Id, ct);
        if (tracked is null)
            return;

        tracked.StatusHistory.Add(
            new DsrStatusHistory
            {
                Id = Guid.NewGuid(),
                DataSubjectRequestId = tracked.Id,
                TenantId = tracked.TenantId,
                FromStatus = tracked.Status,
                ToStatus = tracked.Status, // Status unchanged — this is an audit note only
                Notes = $"[SLA-ESCALATION-{tier}] {notes}",
                OccurredAt = DateTime.UtcNow,
            }
        );

        dsrRepo.Update(tracked);

        // Dispatch webhook event
        await webhookService.DispatchAsync(
            "compliance.dsr_sla_escalated",
            new
            {
                DataSubjectRequestId = tracked.Id,
                SubjectEmail = tracked.SubjectEmail,
                RequestType = tracked.RequestType.ToString(),
                Tier = tier,
                Deadline = tracked.Deadline,
                Message = notes,
            },
            tracked.TenantId,
            ct
        );
    }

    /// <summary>
    /// Idempotency guard — checks if the DSR already has a status-history note
    /// for the given SLA tier to prevent duplicate escalation records.
    /// </summary>
    private static bool HasEscalationNote(DataSubjectRequest dsr, string tier) =>
        dsr.StatusHistory?.Any(h =>
            h.Notes is not null
            && h.Notes.Contains($"[SLA-ESCALATION-{tier}]", StringComparison.OrdinalIgnoreCase)
        )
        ?? false;
}
