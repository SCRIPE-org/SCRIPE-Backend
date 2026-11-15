using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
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

    /// <summary>
    /// Initializes a new instance of <see cref="GetAllWorkspacesQueryHandler"/>.
    /// </summary>
    /// <param name="workspaceRepository">Repository for retrieving enabled platform and module workspaces.</param>
    /// <param name="menuItemRepository">Repository for retrieving menu item definitions.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    public GetAllWorkspacesQueryHandler(
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _workspaceRepository = workspaceRepository;
        _menuItemRepository = menuItemRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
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
        var workspaces =
            _currentUser.IsSuperAdmin || request.IncludeDisabled
                ? await _workspaceRepository.GetAllAsync(ct)
                : await _workspaceRepository.GetAllEnabledAsync(ct);

        // Get menu item counts per workspace (for UI display)
        var allMenuItems = await _menuItemRepository.GetAllIncludingInactiveAsync(ct);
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
