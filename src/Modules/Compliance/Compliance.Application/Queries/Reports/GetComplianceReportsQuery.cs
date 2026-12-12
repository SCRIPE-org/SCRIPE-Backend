namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Query criteria record used to fetch records for get compliance reports query.
/// Contains fields such as TenantId, Page, PageSize.
/// </summary>
/// <param name="TenantId">
/// Null shows every tenant's reports (plus platform-level/global ones, subject to the
/// BaseDbContext tenant query filter -- see GetDsrListQuery for the identical pattern).
/// Otherwise scoped to exactly the given tenant's own reports.
/// </param>
/// <summary>
/// Represents the GetComplianceReportsQuery type.
/// </summary>
public sealed record GetComplianceReportsQuery(Guid? TenantId, int Page = 1, int PageSize = 20)
    : IQuery<Result<object>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Compliance.Enabled";
}
