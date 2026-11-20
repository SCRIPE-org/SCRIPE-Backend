using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get current admin's personal settings.</summary>
public sealed record GetCurrentAdminSettingsQuery() : IQuery<Result<AdminSettingsResponse>>;
