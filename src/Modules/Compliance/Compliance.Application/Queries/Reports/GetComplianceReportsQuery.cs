namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Query to fetch get compliance reports information.
/// </summary>
public sealed record GetComplianceReportsQuery(
    Guid TenantId,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<object>>;
