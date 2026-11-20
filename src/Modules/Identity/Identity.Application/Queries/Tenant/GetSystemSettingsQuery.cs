using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get system-level customization settings.</summary>
public sealed record GetSystemSettingsQuery() : IQuery<Result<SystemSettingsResponse>>;
