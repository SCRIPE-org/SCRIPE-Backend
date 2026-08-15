using Compliance.Domain.Interfaces;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Enforces tenant retention policies.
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
    public string CronExpression => "0 2 * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var policies = await policyRepo.GetDueForEvaluationAsync(batchSize: 500, ct);

        foreach (var policy in policies)
        {
            // Defense in depth: GetDueForEvaluationAsync already excludes system templates
            // (TenantId == null) since there's no concrete tenant to enforce against.
            if (policy.TenantId is not { } policyTenantId)
            {
                logger.LogWarning(
                    "[{JobId}] Skipping policy {PolicyId} — system template policies are not directly enforceable.",
                    JobId, policy.Id);
                continue;
            }

            var execution = new Domain.Entities.RetentionExecution
            {
                Id = Guid.NewGuid(),
                RetentionPolicyId = policy.Id,
                StartedAt = DateTime.UtcNow,
            };

            try
            {
                int totalProcessed = 0;
                var allSuccessful = true;

                foreach (var anonymizer in anonymizers)
                {
                    try
                    {
                        var processed = await anonymizer.EnforceRetentionPolicyAsync(
                            policyTenantId,
                            policy.Category.ToString(),
                            policy.RetentionDays,
                            policy.ExpiryAction,
                            ct);

                        totalProcessed += processed;
                    }
                    catch (Exception ex)
                    {
                        allSuccessful = false;
                        logger.LogError(ex, "[{JobId}] Anonymizer {ModuleName} failed on policy {PolicyId}", JobId, anonymizer.ModuleName, policy.Id);
                    }
                }

                execution.IsSuccessful = allSuccessful;
                execution.RecordsProcessed = totalProcessed;
                execution.RecordsAnonymized = policy.ExpiryAction == "Anonymize" ? totalProcessed : 0;
                execution.RecordsDeleted = policy.ExpiryAction == "Delete" ? totalProcessed : 0;
                execution.CompletedAt = DateTime.UtcNow;

                if (!allSuccessful)
                {
                    execution.ErrorMessage = "One or more anonymizers failed to execute the policy.";
                }

                logger.LogInformation(
                    "[{JobId}] Policy {PolicyId} processed for tenant {TenantId}. Records affected: {Count}",
                    JobId, policy.Id, policyTenantId, totalProcessed);
            }
            catch (Exception ex)
            {
                execution.IsSuccessful = false;
                execution.ErrorMessage = ex.Message;
                logger.LogError(ex, "[{JobId}] Retention policy {PolicyId} failed", JobId, policy.Id);
            }

            policy.NextEvaluationAt = DateTime.UtcNow.AddDays(1);
            policyRepo.Update(policy);
            await executionRepo.AddAsync(execution, ct);
        }

        await uow.SaveChangesAsync(ct);
    }
}
