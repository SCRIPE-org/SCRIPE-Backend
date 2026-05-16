using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dashboard;

public record GetComplianceDashboardQuery(Guid? TenantId) : IRequest<Result<ComplianceDashboardResponse>>;
