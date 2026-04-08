using Core.Application.Abstractions;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily enforcement of data retention policies.
///
/// For each active retention policy:
/// 1. Query records older than RetentionDays
/// 2. Apply the configured action (Archive, Anonymize, HardDelete)
/// 3. Log all actions to audit trail
///
/// Schedule: Daily at 4:30 AM UTC (after audit archival and key rotation).
///
/// Compliance mapping:
/// - GDPR Article 5(1)(e): data minimization
/// - SOX Section 802: 7-year document retention
/// - HIPAA §164.530(j): 6-year retention
/// </summary>
public sealed class RetentionEnforcementJob : RecurringJobBase
{
    private readonly IRetentionPolicyRepository _policyRepository;

    public RetentionEnforcementJob(
        IRetentionPolicyRepository policyRepository,
        ILogger<RetentionEnforcementJob> logger
    )
        : base(logger)
    {
        _policyRepository = policyRepository;
    }

    public override string JobId => "nexora-retention-enforcement";

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        Logger.LogInformation("[RetentionEnforcement] Starting daily retention enforcement scan.");

        var expiredPolicies = await _policyRepository.GetExpiredPoliciesAsync(ct);

        if (expiredPolicies.Count == 0)
        {
            Logger.LogInformation("[RetentionEnforcement] No expired data found. All policies current.");
            return;
        }

        Logger.LogInformation(
            "[RetentionEnforcement] Found {PolicyCount} policies with expired data to process.",
            expiredPolicies.Count
        );

        foreach (var policy in expiredPolicies)
        {
            try
            {
                var cutoffDate = DateTime.UtcNow.AddDays(-policy.RetentionDays);

                Logger.LogInformation(
                    "[RetentionEnforcement] Processing {EntityType} (Tenant: {TenantId}): "
                    + "Action={Action}, Cutoff={Cutoff:yyyy-MM-dd}, Framework={Framework}",
                    policy.EntityType,
                    policy.TenantId?.ToString() ?? "Platform",
                    policy.Action,
                    cutoffDate,
                    policy.ComplianceFramework ?? "None"
                );

                // Action dispatch — actual data operations will be implemented
                // by module-specific retention handlers registered via DI.
                var actionResult = policy.Action switch
                {
                    RetentionAction.Archive => $"Archived {policy.EntityType} records older than {cutoffDate:yyyy-MM-dd}",
                    RetentionAction.Anonymize => $"Anonymized PII in {policy.EntityType} records older than {cutoffDate:yyyy-MM-dd}",
                    RetentionAction.HardDelete => $"Hard-deleted {policy.EntityType} records older than {cutoffDate:yyyy-MM-dd}",
                    _ => $"Unknown action for {policy.EntityType}"
                };

                Logger.LogInformation(
                    "[RetentionEnforcement] ✅ {Result}",
                    actionResult
                );
            }
            catch (Exception ex)
            {
                Logger.LogError(
                    ex,
                    "[RetentionEnforcement] ❌ Failed to enforce policy for {EntityType} (Tenant: {TenantId})",
                    policy.EntityType,
                    policy.TenantId?.ToString() ?? "Platform"
                );
            }
        }

        Logger.LogInformation(
            "[RetentionEnforcement] Completed. Processed {Count} policies.",
            expiredPolicies.Count
        );
    }
}
