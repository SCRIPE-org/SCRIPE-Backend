using System.Linq.Expressions;
using AstraFlow.Mapper;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Entities;

namespace Identity.Application.Projections;

/// <summary>
/// AstraFlow projection for Permission → PermissionListResponse.
///
/// Pushes the SELECT clause to the database via EF Core IQueryable, avoiding full
/// entity materialization for list queries.
///
/// NOTE: <c>Id</c> is projected as the raw Guid string. Callers MUST apply
/// <see cref="Core.Application.Abstractions.IIdEncryptionService"/> to the result
/// set after materialization if encrypted IDs are required in the API response.
/// The convention is that repositories or query handlers do this post-step.
/// </summary>
public sealed class PermissionListProjection : IProjection<Permission, PermissionListResponse>
{
    public Expression<Func<Permission, PermissionListResponse>> Expression =>
        p => new PermissionListResponse(
            p.Id.ToString(),
            p.Resource + "." + p.Action,
            p.DescriptionEn,
            p.DescriptionAr,
            p.Category
        );
}
