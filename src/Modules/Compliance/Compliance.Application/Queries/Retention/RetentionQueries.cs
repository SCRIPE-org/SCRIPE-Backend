using Compliance.Application.DTOs;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Queries.Retention;

// ── Get Retention Policies ─────────────────────────────────────────────────────

public record GetRetentionPoliciesQuery(Guid TenantId) : IQuery<List<RetentionPolicyResponse>>;

public class GetRetentionPoliciesQueryHandler(
    IRetentionPolicyRepository policyRepo,
    IRetentionExecutionRepository executionRepo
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
                e.Id.ToString(), e.RecordsProcessed, e.RecordsAnonymized,
                e.RecordsDeleted, e.IsSuccessful, e.ErrorMessage,
                e.StartedAt, e.CompletedAt
            )).ToList();

            responses.Add(new RetentionPolicyResponse(
                policy.Id.ToString(), policy.Category, policy.RetentionDays,
                policy.MinRetentionDays, policy.MaxRetentionDays, policy.ExpiryAction,
                policy.NextEvaluationAt, policy.IsActive, execResponses
            ));
        }

        return Result.Success(responses);
    }
}

// ── Get Retention Executions ───────────────────────────────────────────────────

public record GetRetentionExecutionsQuery(
    Guid TenantId,
    int Page = 1,
    int PageSize = 20
) : IQuery<List<RetentionExecutionResponse>>;

public class GetRetentionExecutionsQueryHandler(
    IRetentionPolicyRepository policyRepo,
    IRetentionExecutionRepository executionRepo
) : IQueryHandler<GetRetentionExecutionsQuery, List<RetentionExecutionResponse>>
{
    public async Task<Result<List<RetentionExecutionResponse>>> Handle(
        GetRetentionExecutionsQuery request, CancellationToken ct)
    {
        var policies = await policyRepo.GetByTenantAsync(request.TenantId, ct);
        var results = new List<RetentionExecutionResponse>();

        foreach (var policy in policies)
        {
            var execs = await executionRepo.GetByPolicyAsync(
                policy.Id, request.Page, request.PageSize, ct);

            results.AddRange(execs.Select(e => new RetentionExecutionResponse(
                e.Id.ToString(), e.RecordsProcessed, e.RecordsAnonymized,
                e.RecordsDeleted, e.IsSuccessful, e.ErrorMessage,
                e.StartedAt, e.CompletedAt
            )));
        }

        return Result.Success(results
            .OrderByDescending(e => e.StartedAt)
            .Take(request.PageSize)
            .ToList());
    }
}
