using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Query to fetch get compliance report by id information.
/// </summary>
public sealed record GetComplianceReportByIdQuery(Guid Id) : IQuery<Result<ComplianceReportResponse>>;
