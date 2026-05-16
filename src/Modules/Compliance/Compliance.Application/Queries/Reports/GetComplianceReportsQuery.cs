namespace Compliance.Application.Queries.Reports;

public record GetComplianceReportsQuery(
    Guid TenantId,
    int Page = 1,
    int PageSize = 20
) : IRequest<Result<object>>;
