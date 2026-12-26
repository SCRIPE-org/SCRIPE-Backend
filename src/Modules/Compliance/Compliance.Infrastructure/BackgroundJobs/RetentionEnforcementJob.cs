using Compliance.Domain.Interfaces;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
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
    ILogger<RetentionEnforcementJob> logger,
    IRlsElevationScope? rlsElevation = null
) : IAutoRegisteredJob
{
    public string JobId => "compliance-retention-enforcement";
    public string CronExpression => "0 2 * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var rlsScope =
            rlsElevation?.Begin(
                RlsElevationReason.BackgroundJob,
                "RetentionEnforcementJob.Execute cross-tenant retention enforcement"
            )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "RetentionEnforcementJob.Execute cross-tenant retention enforcement",
                logger
            );
        var policies = await policyRepo.GetDueForEvaluationAsync(batchSize: 500, ct);

        foreach (var policy in policies)
        {
            // Defense in depth: GetDueForEvaluationAsync already excludes system templates
            // (TenantId == null) since there's no concrete tenant to enforce against.
            if (policy.TenantId is not { } policyTenantId)
            {
                logger.LogWarning(
                    "[{JobId}] Skipping policy {PolicyId} — system template policies are not directly enforceable.",
                    JobId,
                    policy.Id
                );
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
                // Tracked separately from success: a policy naming a category NO module implements is
                // not a failure of any anonymizer, it is a misconfigured (or unimplemented) policy --
                // and it used to record a green execution having done nothing, forever, with no signal.
                var handledByAnyModule = false;
                var declineReasons = new List<string>();

                foreach (var anonymizer in anonymizers)
                {
                    try
                    {
                        var outcome = await anonymizer.EnforceRetentionPolicyAsync(
                            policyTenantId,
                            policy.Category.ToString(),
                            policy.RetentionDays,
                            policy.ExpiryAction,
                            ct
                        );

                        if (outcome.Handled)
                        {
                            handledByAnyModule = true;
                            totalProcessed += outcome.RecordsProcessed;
                        }
                        else if (outcome.NotHandledReason is { Length: > 0 } reason)
                        {
                            declineReasons.Add($"{anonymizer.ModuleName}: {reason}");
                        }
                    }
                    catch (Exception ex)
                    {
                        allSuccessful = false;
                        logger.LogError(
                            ex,
                            "[{JobId}] Anonymizer {ModuleName} failed on policy {PolicyId}",
                            JobId,
                            anonymizer.ModuleName,
                            policy.Id
                        );
                    }
                }

                if (!handledByAnyModule && allSuccessful)
                {
                    // Recorded as UNSUCCESSFUL on purpose. The job ran fine; the policy is
                    // unenforceable, which is the thing an operator needs to see. Reporting success
                    // here is what let two dead category branches survive unnoticed.
                    allSuccessful = false;
                    logger.LogWarning(
                        "[{JobId}] Policy {PolicyId} names category '{Category}', which no registered module enforces. Declines: {Declines}",
                        JobId,
                        policy.Id,
                        policy.Category,
                        string.Join(" | ", declineReasons)
                    );
                }

                execution.IsSuccessful = allSuccessful;
                execution.RecordsProcessed = totalProcessed;
                execution.RecordsAnonymized =
                    policy.ExpiryAction == "Anonymize" ? totalProcessed : 0;
                execution.RecordsDeleted = policy.ExpiryAction == "Delete" ? totalProcessed : 0;
                execution.CompletedAt = DateTime.UtcNow;

                if (!allSuccessful)
                {
                    execution.ErrorMessage = handledByAnyModule
                        ? "One or more anonymizers failed to execute the policy."
                        : $"No registered module enforces retention category '{policy.Category}'."
                            + (
                                declineReasons.Count > 0
                                    ? " " + string.Join(" | ", declineReasons)
                                    : string.Empty
                            );
                }

                logger.LogInformation(
                    "[{JobId}] Policy {PolicyId} processed for tenant {TenantId}. Records affected: {Count}",
                    JobId,
                    policy.Id,
                    policyTenantId,
                    totalProcessed
                );
            }
            catch (Exception ex)
            {
                execution.IsSuccessful = false;
                execution.ErrorMessage = ex.Message;
                logger.LogError(
                    ex,
                    "[{JobId}] Retention policy {PolicyId} failed",
                    JobId,
                    policy.Id
                );
            }

            policy.NextEvaluationAt = DateTime.UtcNow.AddDays(1);
            policyRepo.Update(policy);
            await executionRepo.AddAsync(execution, ct);
        }

        await uow.SaveChangesAsync(ct);
    }
}
