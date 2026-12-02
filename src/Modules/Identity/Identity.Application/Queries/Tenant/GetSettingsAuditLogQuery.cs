using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get paginated settings audit log for the current tenant.</summary>
public sealed record GetSettingsAuditLogQuery(int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<SettingsAuditLogEntry>>>;
