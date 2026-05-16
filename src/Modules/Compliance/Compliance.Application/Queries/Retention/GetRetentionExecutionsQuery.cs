using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Retention;

public record GetRetentionExecutionsQuery(
    Guid TenantId,
    int Page = 1,
    int PageSize = 20
) : IRequest<Result<List<RetentionExecutionResponse>>>;
