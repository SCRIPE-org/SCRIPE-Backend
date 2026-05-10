using AstraFlow.Mapper;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetPermissionsQuery
/// </summary>
public sealed class GetPermissionsQueryHandler
    : IQueryHandler<GetPermissionsQuery, List<PermissionResponse>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IMapper _mapper;

    public GetPermissionsQueryHandler(IPermissionRepository permissionRepository, IMapper mapper)
    {
        _permissionRepository = permissionRepository;
        _mapper = mapper;
    }

    public async Task<Result<List<PermissionResponse>>> Handle(
        GetPermissionsQuery request,
        CancellationToken ct
    )
    {
        var permissions = await _permissionRepository.GetAllAsync(ct);

        // Filter by category if specified
        if (!string.IsNullOrEmpty(request.Category))
        {
            permissions = permissions
                .Where(p =>
                    p.Category?.Equals(request.Category, StringComparison.OrdinalIgnoreCase) == true
                )
                .ToList();
        }

        // Filter by search term
        if (!string.IsNullOrEmpty(request.Search))
        {
            var search = request.Search.ToLowerInvariant();
            permissions = permissions
                .Where(p =>
                    p.Resource.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || p.Action.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (
                        (p.DescriptionEn != null && p.DescriptionEn.Contains(search, StringComparison.OrdinalIgnoreCase))
                        || (p.DescriptionAr != null && p.DescriptionAr.Contains(search, StringComparison.OrdinalIgnoreCase))
                    )
                )
                .ToList();
        }

        var orderedPermissions = permissions
            .OrderBy(p => p.Category)
            .ThenBy(p => p.DisplayOrder)
            .ThenBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToList();

        return _mapper.Map<List<PermissionResponse>>(orderedPermissions);
    }
}
