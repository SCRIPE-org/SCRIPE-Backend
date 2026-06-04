using AstraFlow.Mapper;
using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetPermissionsQuery.
/// Uses IQueryable filtering at the database level, then maps to PermissionResponse via IMapper.
/// </summary>
public sealed class GetPermissionsQueryHandler
    : IRequestHandler<GetPermissionsQuery, Result<List<PermissionResponse>>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IMapper _mapper;

    public GetPermissionsQueryHandler(
        IPermissionRepository permissionRepository,
        IMapper mapper
    )
    {
        _permissionRepository = permissionRepository;
        _mapper = mapper;
    }

    public async Task<Result<List<PermissionResponse>>> Handle(
        GetPermissionsQuery request,
        CancellationToken ct
    )
    {
        var query = _permissionRepository.AsNoTracking().Where(p => !p.IsDeleted);

        // Filter by category if specified (DB-level)
        if (!string.IsNullOrEmpty(request.Category))
        {
            query = query.Where(p =>
                p.Category != null && p.Category.ToLower() == request.Category.ToLower()
            );
        }

        // Filter by search term (DB-level)
        if (!string.IsNullOrEmpty(request.Search))
        {
            var s = request.Search.ToLower();
            query = query.Where(p =>
                p.Resource.ToLower().Contains(s)
                || p.Action.ToLower().Contains(s)
                || (p.DescriptionEn != null && p.DescriptionEn.ToLower().Contains(s))
                || (p.DescriptionAr != null && p.DescriptionAr.ToLower().Contains(s))
            );
        }

        var permissions = await query
            .OrderBy(p => p.Category)
            .ThenBy(p => p.DisplayOrder)
            .ThenBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToListAsync(ct);

        return _mapper.Map<List<PermissionResponse>>(permissions);
    }
}
