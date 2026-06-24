using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Retention;

/// <summary>
/// Query criteria record used to fetch records for get retention executions query.
/// Contains fields such as TenantId, Page, PageSize.
/// </summary>
public sealed record GetRetentionExecutionsQuery(
    Guid TenantId,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<List<RetentionExecutionResponse>>>;
