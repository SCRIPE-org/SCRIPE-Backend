using AstraFlow.Mapper;
using AstraFlow.Mapper.EntityFrameworkCore;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Queries;

/// <summary>Executes the filtered permission response projection in the database provider.</summary>
internal sealed class PermissionListProjectionQuery(
    IPermissionRepository permissionRepository,
    IProjectionRegistry projectionRegistry
) : IPermissionListProjectionQuery
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<PermissionResponse>> ExecuteAsync(
        string? category,
        string? search,
        CancellationToken cancellationToken = default
    )
    {
        var query = permissionRepository.AsNoTracking().Where(permission => !permission.IsDeleted);

        if (!string.IsNullOrEmpty(category))
        {
            var normalizedCategory = category.ToLowerInvariant();
            query = query.Where(permission =>
                permission.Category != null && permission.Category.ToLower() == normalizedCategory
            );
        }

        if (!string.IsNullOrEmpty(search))
        {
            var normalizedSearch = search.ToLowerInvariant();
            query = query.Where(permission =>
                permission.Resource.ToLower().Contains(normalizedSearch)
                || permission.Action.ToLower().Contains(normalizedSearch)
                || (
                    permission.DescriptionEn != null
                    && permission.DescriptionEn.ToLower().Contains(normalizedSearch)
                )
                || (
                    permission.DescriptionAr != null
                    && permission.DescriptionAr.ToLower().Contains(normalizedSearch)
                )
            );
        }

        return await query
            .OrderBy(permission => permission.Category)
            .ThenBy(permission => permission.DisplayOrder)
            .ThenBy(permission => permission.Resource)
            .ThenBy(permission => permission.Action)
            .ProjectWith<Permission, PermissionResponse>(projectionRegistry)
            .ToListAsync(cancellationToken);
    }
}
