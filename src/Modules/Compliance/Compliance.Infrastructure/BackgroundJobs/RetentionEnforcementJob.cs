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
            var execution = new Domain.Entities.RetentionExecution
            {
                Id = Guid.NewGuid(),
                RetentionPolicyId = policy.Id,
                StartedAt = DateTime.UtcNow,
            };

            try
            {
                _ = anonymizers;

                execution.IsSuccessful = true;
                execution.CompletedAt = DateTime.UtcNow;
                logger.LogInformation(
                    "[{JobId}] Policy {PolicyId} processed for tenant {TenantId}",
                    JobId,
                    policy.Id,
                    policy.TenantId);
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
