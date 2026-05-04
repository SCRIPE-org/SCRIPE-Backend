using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;

namespace Compliance.Application.Queries.Retention;

public class GetRetentionPoliciesQueryHandler(
    IRetentionPolicyRepository policyRepo,
    IRetentionExecutionRepository executionRepo,
    IIdEncryptionService enc
) : IQueryHandler<GetRetentionPoliciesQuery, List<RetentionPolicyResponse>>
{
    public async Task<Result<List<RetentionPolicyResponse>>> Handle(
        GetRetentionPoliciesQuery request, CancellationToken ct)
    {
        var policies = await policyRepo.GetByTenantAsync(request.TenantId, ct);

        var responses = new List<RetentionPolicyResponse>();
        foreach (var policy in policies)
        {
            var executions = await executionRepo.GetByPolicyAsync(policy.Id, 1, 5, ct);
            var execResponses = executions.Select(e => new RetentionExecutionResponse(
                enc.Encrypt(e.Id), e.RecordsProcessed, e.RecordsAnonymized,
                e.RecordsDeleted, e.IsSuccessful, e.ErrorMessage,
                e.StartedAt, e.CompletedAt
            )).ToList();

            responses.Add(new RetentionPolicyResponse(
                enc.Encrypt(policy.Id), policy.Category, policy.RetentionDays,
                policy.MinRetentionDays, policy.MaxRetentionDays, policy.ExpiryAction,
                policy.NextEvaluationAt, policy.IsActive, execResponses
            ));
        }

        return Result.Success(responses);
    }
}
