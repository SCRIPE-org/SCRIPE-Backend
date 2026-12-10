using System.Linq.Expressions;
using AstraFlow.Mapper;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Entities;

namespace Identity.Application.Projections;

/// <summary>
/// Database projection for the permission catalog response.
/// The public identifier is materialized as a Guid string, then encrypted by the query handler.
/// </summary>
public sealed class PermissionResponseProjection : IProjection<Permission, PermissionResponse>
{
    public Expression<Func<Permission, PermissionResponse>> Expression =>
        permission => new PermissionResponse(
            permission.Id.ToString(),
            permission.Resource,
            permission.Action,
            permission.Resource + "." + permission.Action,
            permission.DefaultScope,
            permission.DescriptionEn,
            permission.DescriptionAr,
            permission.NameEn,
            permission.NameAr,
            permission.Category,
            permission.DisplayOrder,
            permission.PlatformOnly,
            (IReadOnlyList<string>?)null
        );
}
