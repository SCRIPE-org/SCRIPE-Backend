using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Get permission by ID
/// </summary>
public sealed record GetPermissionByIdQuery(string Id) : IQuery<Result<PermissionResponse>>;
