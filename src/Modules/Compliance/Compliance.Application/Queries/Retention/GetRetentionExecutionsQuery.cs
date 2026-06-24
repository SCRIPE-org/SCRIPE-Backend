using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Retention;

/// <summary>
/// Query to fetch get retention executions information.
/// </summary>
public sealed record GetRetentionExecutionsQuery(
    Guid TenantId,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<List<RetentionExecutionResponse>>>;
