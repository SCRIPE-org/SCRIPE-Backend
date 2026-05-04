using Compliance.Application.DTOs;

namespace Compliance.Application.Queries.Reports;

public record GetComplianceReportByIdQuery(Guid Id) : IQuery<ComplianceReportResponse>;
