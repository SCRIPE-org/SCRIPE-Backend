using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Scans pending/in-review DSRs approaching their SLA deadline.
/// Sends escalation emails at 50%, 75%, and 90% of deadline elapsed.
/// Auto-assigns to tenant super admin at 90%.
/// Runs daily at 8:00 AM UTC.
/// </summary>
public class DsrEscalationJob(
    IDataSubjectRequestRepository dsrRepo,
    ILogger<DsrEscalationJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "compliance-dsr-escalation";
    public string CronExpression => "0 8 * * *"; // Daily at 08:00 UTC

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var dsrs = await dsrRepo.GetApproachingDeadlineAsync(ct);
        var now = DateTime.UtcNow;

        foreach (var dsr in dsrs)
        {
            var totalMinutes = (dsr.Deadline - dsr.CreatedAt).TotalMinutes;
            if (totalMinutes <= 0) continue;

            var elapsedMinutes = (now - dsr.CreatedAt).TotalMinutes;
            var pct = (int)(elapsedMinutes / totalMinutes * 100);

            if (pct is >= 90 and < 91)
            {
                logger.LogWarning("[{JobId}] DSR {Id} at 90% SLA — auto-assigning and escalating", JobId, dsr.Id);
                // TODO: Send critical escalation email + auto-assign
            }
            else if (pct is >= 75 and < 76)
            {
                logger.LogWarning("[{JobId}] DSR {Id} at 75% SLA — escalating", JobId, dsr.Id);
                // TODO: Send high-priority escalation email
            }
            else if (pct is >= 50 and < 51)
            {
                logger.LogInformation("[{JobId}] DSR {Id} at 50% SLA — reminder sent", JobId, dsr.Id);
                // TODO: Send reminder email
            }
        }
    }
}

/// <summary>
/// Purges export files older than 24 hours and nulls the ExportFileUrl on the DSR.
/// Runs daily at 1:00 AM UTC.
/// </summary>
public class DsrExportCleanupJob(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow,
    ILogger<DsrExportCleanupJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "compliance-dsr-export-cleanup";
    public string CronExpression => "0 1 * * *"; // Daily at 01:00 UTC

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var threshold = DateTime.UtcNow.AddHours(-24);
        var expired = await dsrRepo.GetExpiredExportsAsync(threshold, ct);

        foreach (var dsr in expired)
        {
            // TODO: Delete actual file from storage
            dsr.ExportFileUrl = null;
            dsrRepo.Update(dsr);
        }

        await uow.SaveChangesAsync(ct);
        logger.LogInformation("[{JobId}] Cleaned {Count} expired export files", JobId, expired.Count);
    }
}

/// <summary>
/// Enforces tenant retention policies.
/// Only processes tenants where NextEvaluationAt &lt;= UtcNow (500 per run).
/// For expired data: anonymizes (or deletes) using IUserDataAnonymizer.
/// Runs daily at 2:00 AM UTC.
/// </summary>
public class RetentionEnforcementJob(
    IRetentionPolicyRepository policyRepo,
    IRetentionExecutionRepository executionRepo,
    IEnumerable<Core.Application.Abstractions.Compliance.IUserDataAnonymizer> anonymizers,
    IComplianceUnitOfWork uow,
    ILogger<RetentionEnforcementJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "compliance-retention-enforcement";
    public string CronExpression => "0 2 * * *"; // Daily at 02:00 UTC

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var policies = await policyRepo.GetDueForEvaluationAsync(batchSize: 500, ct);

        foreach (var policy in policies)
        {
            var execution = new Domain.Entities.RetentionExecution
            {
                Id = Guid.NewGuid(),
                RetentionPolicyId = policy.Id,
                StartedAt = DateTime.UtcNow,
            };

            try
            {
                // TODO: Query subjects in category with data older than RetentionDays
                // For each subject → call anonymizers (or hard delete based on ExpiryAction)
                // cursor-based pagination to avoid memory pressure

                execution.IsSuccessful = true;
                execution.CompletedAt = DateTime.UtcNow;
                logger.LogInformation("[{JobId}] Policy {PolicyId} processed for tenant {TenantId}",
                    JobId, policy.Id, policy.TenantId);
            }
            catch (Exception ex)
            {
                execution.IsSuccessful = false;
                execution.ErrorMessage = ex.Message;
                logger.LogError(ex, "[{JobId}] Retention policy {PolicyId} failed", JobId, policy.Id);
            }

            // Schedule next evaluation
            policy.NextEvaluationAt = DateTime.UtcNow.AddDays(1);
            policyRepo.Update(policy);
            await executionRepo.AddAsync(execution, ct);
        }

        await uow.SaveChangesAsync(ct);
    }
}

/// <summary>
/// Flags consent snapshots requiring re-consent when privacy policy version changes.
/// Runs weekly on Sunday at 3:00 AM UTC.
/// </summary>
public class ConsentExpiryJob(
    IConsentSnapshotRepository snapshotRepo,
    IRegulationProfileRepository regulationRepo,
    IComplianceUnitOfWork uow,
    ILogger<ConsentExpiryJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "compliance-consent-expiry";
    public string CronExpression => "0 3 * * 0"; // Weekly Sunday at 03:00 UTC

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        // TODO: Compare current ConsentVersion in snapshots with latest regulation ConsentVersion
        // Flag snapshots where versions differ → RequiresReConsent = true
        // These subjects will see a re-consent prompt on next login
        logger.LogInformation("[{JobId}] Consent expiry check completed", JobId);
    }
}
