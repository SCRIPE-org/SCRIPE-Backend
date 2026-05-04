using Compliance.Application.DTOs;

namespace Compliance.Application.Queries.Dashboard;

public record GetComplianceDashboardQuery(Guid? TenantId) : IQuery<ComplianceDashboardResponse>;
