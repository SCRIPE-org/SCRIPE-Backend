using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Reports;

public sealed record GetComplianceReportByIdQuery(Guid Id) : IQuery<Result<ComplianceReportResponse>>;
