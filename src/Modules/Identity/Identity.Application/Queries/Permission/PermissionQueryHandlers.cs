using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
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
                        p.Description?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false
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

/// <summary>
/// Handler for GetMyPermissionsQuery - returns only permissions assigned to current user
/// </summary>
public sealed class GetMyPermissionsQueryHandler
    : IQueryHandler<GetMyPermissionsQuery, List<PermissionResponse>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    public GetMyPermissionsQueryHandler(
        IPermissionRepository permissionRepository, 
        ICurrentUser currentUser,
        IMapper mapper)
    {
        _permissionRepository = permissionRepository;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<Result<List<PermissionResponse>>> Handle(
        GetMyPermissionsQuery request,
        CancellationToken ct
    )
    {
        var allPermissions = await _permissionRepository.GetAllAsync(ct);
        
        // Filter to only permissions the user has
        var userPermissionCodes = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var permissions = allPermissions
            .Where(p => userPermissionCodes.Contains($"{p.Resource}.{p.Action}"))
            .ToList();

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
                        p.Description?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false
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

/// <summary>
/// Handler for GetPermissionByIdQuery
/// </summary>
public sealed class GetPermissionByIdQueryHandler
    : IQueryHandler<GetPermissionByIdQuery, PermissionResponse>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetPermissionByIdQueryHandler(
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<PermissionResponse>> Handle(
        GetPermissionByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid permission ID");
        }

        var permission = await _permissionRepository.GetByIdAsync(id, ct);
        if (permission == null)
        {
            return Error.NotFound("Permission not found");
        }

        return _mapper.Map<PermissionResponse>(permission);
    }
}

/// <summary>
/// Handler for GetPermissionCategoriesQuery
/// </summary>
public sealed class GetPermissionCategoriesQueryHandler
    : IQueryHandler<GetPermissionCategoriesQuery, List<string>>
{
    private readonly IPermissionRepository _permissionRepository;

    public GetPermissionCategoriesQueryHandler(IPermissionRepository permissionRepository)
    {
        _permissionRepository = permissionRepository;
    }

    public async Task<Result<List<string>>> Handle(
        GetPermissionCategoriesQuery request,
        CancellationToken ct
    )
    {
        var permissions = await _permissionRepository.GetAllAsync(ct);

        var categories = permissions
            .Where(p => !string.IsNullOrEmpty(p.Category))
            .Select(p => p.Category!)
            .Distinct()
            .OrderBy(c => c)
            .ToList();

        return categories;
    }
}
