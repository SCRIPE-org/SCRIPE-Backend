using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetPermissionCategoriesQuery
/// </summary>
public sealed class GetPermissionCategoriesQueryHandler
    : IRequestHandler<GetPermissionCategoriesQuery, Result<List<string>>>
{
    private readonly IPermissionRepository _permissionRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="GetPermissionCategoriesQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    public GetPermissionCategoriesQueryHandler(IPermissionRepository permissionRepository)
    {
        _permissionRepository = permissionRepository;
    }

    /// <summary>
    /// Handles <see cref="GetPermissionCategoriesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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
