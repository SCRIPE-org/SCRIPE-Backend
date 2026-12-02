using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Retention;

/// <summary>
/// Executes read operations to resolve the <see cref="GetRetentionPolicies"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetRetentionPoliciesQueryHandler(
    IRetentionPolicyRepository policyRepo,
    IRetentionExecutionRepository executionRepo,
    IIdEncryptionService enc
) : IRequestHandler<GetRetentionPoliciesQuery, Result<List<RetentionPolicyResponse>>>
{
    public async Task<Result<List<RetentionPolicyResponse>>> Handle(
        GetRetentionPoliciesQuery request,
        CancellationToken ct
    )
    {
        var policies = await policyRepo.GetByTenantAsync(request.TenantId, ct);

        var responses = new List<RetentionPolicyResponse>();
        foreach (var policy in policies)
        {
            var executions = await executionRepo.GetByPolicyAsync(policy.Id, 1, 5, ct);
            var execResponses = executions
                .Select(e => new RetentionExecutionResponse(
                    enc.Encrypt(e.Id),
                    e.RecordsProcessed,
                    e.RecordsAnonymized,
                    e.RecordsDeleted,
                    e.IsSuccessful,
                    e.ErrorMessage,
                    e.StartedAt,
                    e.CompletedAt
                ))
                .ToList();

            responses.Add(
                new RetentionPolicyResponse(
                    enc.Encrypt(policy.Id),
                    policy.Category,
                    policy.RetentionDays,
                    policy.MinRetentionDays,
                    policy.MaxRetentionDays,
                    policy.ExpiryAction,
                    policy.NextEvaluationAt,
                    policy.IsActive,
                    execResponses
                )
            );
        }

        return Result.Success(responses);
    }
}
