using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Core.Application.Common;

namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Query criteria record used to fetch records for get compliance report by id query.
/// Contains fields such as Id.
/// </summary>
public sealed record GetComplianceReportByIdQuery(Guid Id)
    : IQuery<Result<ComplianceReportResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Compliance.Enabled";
}
