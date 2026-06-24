namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Query criteria record used to fetch records for get compliance reports query.
/// Contains fields such as TenantId, Page, PageSize.
/// </summary>
public sealed record GetComplianceReportsQuery(
    Guid TenantId,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<object>>;
