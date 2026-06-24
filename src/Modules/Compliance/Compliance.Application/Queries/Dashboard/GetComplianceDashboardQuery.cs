using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dashboard;

/// <summary>
/// Query to fetch get compliance dashboard information.
/// </summary>
public sealed record GetComplianceDashboardQuery(Guid? TenantId) : IQuery<Result<ComplianceDashboardResponse>>;
