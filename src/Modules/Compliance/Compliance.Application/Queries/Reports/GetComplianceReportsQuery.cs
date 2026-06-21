namespace Compliance.Application.Queries.Reports;

public sealed record GetComplianceReportsQuery(
    Guid TenantId,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<object>>;
