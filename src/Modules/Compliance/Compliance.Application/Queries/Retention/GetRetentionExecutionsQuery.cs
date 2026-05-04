using Compliance.Application.DTOs;

namespace Compliance.Application.Queries.Retention;

public record GetRetentionExecutionsQuery(
    Guid TenantId,
    int Page = 1,
    int PageSize = 20
) : IQuery<List<RetentionExecutionResponse>>;
