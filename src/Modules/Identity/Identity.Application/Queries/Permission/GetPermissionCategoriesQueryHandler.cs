using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetPermissionCategoriesQuery
/// </summary>
public sealed class GetPermissionCategoriesQueryHandler
    : IRequestHandler<GetPermissionCategoriesQuery, Result<List<string>>>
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
