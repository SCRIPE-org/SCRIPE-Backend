using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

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

    /// <summary>Initializes a new instance of <see cref="GetPermissionsQueryHandler"/>.</summary>
    public GetPermissionsQueryHandler(IPermissionRepository permissionRepository, IMapper mapper)
    {
        _permissionRepository = permissionRepository;
        _mapper = mapper;
    }

    /// <summary>Handles the filtered permissions query and maps entities to response DTOs.</summary>
    public async Task<Result<List<PermissionResponse>>> Handle(
        GetPermissionsQuery request,
        CancellationToken ct
    )
    {
        var permissions = await _permissionRepository.GetFilteredAsync(
            request.Category,
            request.Search,
            ct
        );

        return _mapper.Map<List<PermissionResponse>>(permissions);
    }
}
