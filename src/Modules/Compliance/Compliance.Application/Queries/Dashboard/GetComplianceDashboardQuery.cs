using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dashboard;

public sealed record GetComplianceDashboardQuery(Guid? TenantId) : IQuery<Result<ComplianceDashboardResponse>>;
