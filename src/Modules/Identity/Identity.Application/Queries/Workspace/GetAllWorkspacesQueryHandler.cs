using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Workspace;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Workspace;

/// <summary>
/// Executes read operations to resolve the <see cref="GetAllWorkspacesQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetAllWorkspacesQueryHandler
    : IRequestHandler<GetAllWorkspacesQuery, Result<IReadOnlyList<WorkspaceResponse>>>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer? _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAllWorkspacesQueryHandler"/>.
    /// </summary>
    /// <param name="workspaceRepository">Repository for retrieving enabled platform and module workspaces.</param>
    /// <param name="menuItemRepository">Repository for retrieving menu item definitions.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="localizer">Optional localizer for authorization error messages.</param>
    public GetAllWorkspacesQueryHandler(
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer? localizer = null
    )
    {
        _workspaceRepository = workspaceRepository;
        _menuItemRepository = menuItemRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetAllWorkspacesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<IReadOnlyList<WorkspaceResponse>>> Handle(
        GetAllWorkspacesQuery request,
        CancellationToken ct
    )
    {
        if (
            !_currentUser.IsAuthenticated
            || (
                !_currentUser.IsSuperAdmin
                && !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("menus.view")
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l?["auth.forbidden"] ?? "auth.forbidden"
            );
        }

        // Only privileged SuperAdmins / system-protected platform admins may enumerate disabled
        // workspaces and inactive menu item counts — never grant that via `|| request.IncludeDisabled`.
        var canIncludeDisabled =
            _currentUser.IsSuperAdmin || _currentUser.IsSystemProtectedAdmin;
        var includeDisabled = request.IncludeDisabled && canIncludeDisabled;

        var workspaces = includeDisabled
            ? await _workspaceRepository.GetAllAsync(ct)
            : await _workspaceRepository.GetAllEnabledAsync(ct);

        // Get menu item counts per workspace (active-only unless caller may inspect disabled state)
        var allMenuItems = includeDisabled
            ? await _menuItemRepository.GetAllIncludingInactiveAsync(ct)
            : await _menuItemRepository.GetAllActiveAsync(ct);
        var countByWorkspace = allMenuItems
            .Where(m => m.WorkspaceId.HasValue)
            .GroupBy(m => m.WorkspaceId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var responses = workspaces
            .Select(w => new WorkspaceResponse(
                _idEncryption.Encrypt(w.Id),
                w.Key,
                w.NameEn,
                w.NameAr,
                w.Icon,
                w.SortOrder,
                w.IsSystem,
                w.IsEnabled,
                w.ColorHue,
                w.ColorChroma,
                countByWorkspace.GetValueOrDefault(w.Id, 0)
            ))
            .ToList();

        return Result<IReadOnlyList<WorkspaceResponse>>.Success(
            (IReadOnlyList<WorkspaceResponse>)responses
        );
    }
}
