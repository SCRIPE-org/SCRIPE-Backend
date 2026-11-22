using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Retention;

/// <summary>
/// Executes read operations to resolve the <see cref="GetRetentionExecutions"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetRetentionExecutionsQueryHandler(
    IRetentionPolicyRepository policyRepo,
    IRetentionExecutionRepository executionRepo,
    IIdEncryptionService enc
) : IRequestHandler<GetRetentionExecutionsQuery, Result<List<RetentionExecutionResponse>>>
{
    public async Task<Result<List<RetentionExecutionResponse>>> Handle(
        GetRetentionExecutionsQuery request,
        CancellationToken ct
    )
    {
        var policies = await policyRepo.GetByTenantAsync(request.TenantId, ct);
        var results = new List<RetentionExecutionResponse>();

        foreach (var policy in policies)
        {
            var execs = await executionRepo.GetByPolicyAsync(
                policy.Id,
                request.Page,
                request.PageSize,
                ct
            );

            results.AddRange(
                execs.Select(e => new RetentionExecutionResponse(
                    enc.Encrypt(e.Id),
                    e.RecordsProcessed,
                    e.RecordsAnonymized,
                    e.RecordsDeleted,
                    e.IsSuccessful,
                    e.ErrorMessage,
                    e.StartedAt,
                    e.CompletedAt
                ))
            );
        }

        return Result.Success(
            results.OrderByDescending(e => e.StartedAt).Take(request.PageSize).ToList()
        );
    }
}
