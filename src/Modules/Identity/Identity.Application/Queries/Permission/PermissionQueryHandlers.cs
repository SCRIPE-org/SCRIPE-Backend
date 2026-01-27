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
    private readonly IIdEncryptionService _idEncryption;

    public GetPermissionsQueryHandler(
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption
    )
    {
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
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

        var response = permissions
            .OrderBy(p => p.Category)
            .ThenBy(p => p.DisplayOrder)
            .ThenBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .Select(p => new PermissionResponse(
                Id: _idEncryption.Encrypt(p.Id),
                Resource: p.Resource,
                Action: p.Action,
                Code: $"{p.Resource}.{p.Action}",
                Description: p.Description,
                Category: p.Category,
                DefaultScope: p.DefaultScope,
                DisplayOrder: p.DisplayOrder
            ))
            .ToList();

        return response;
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

    public GetPermissionByIdQueryHandler(
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption
    )
    {
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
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

        return new PermissionResponse(
            Id: _idEncryption.Encrypt(permission.Id),
            Resource: permission.Resource,
            Action: permission.Action,
            Code: $"{permission.Resource}.{permission.Action}",
            Description: permission.Description,
            Category: permission.Category,
            DefaultScope: permission.DefaultScope,
            DisplayOrder: permission.DisplayOrder
        );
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
