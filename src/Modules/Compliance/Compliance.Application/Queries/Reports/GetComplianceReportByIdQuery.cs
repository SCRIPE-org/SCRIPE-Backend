using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Reports;

public record GetComplianceReportByIdQuery(Guid Id) : IRequest<Result<ComplianceReportResponse>>;
