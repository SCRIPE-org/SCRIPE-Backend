using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Returns lightweight workspace metadata stubs (no menu items) for all enabled workspaces
/// the current admin has access to.
///
/// Called by the NavigationProvider on login to populate the primary rail workspace switcher.
/// Menu items for each workspace are fetched lazily on demand (JIT) via GetMyMenuQuery
/// with a WorkspaceKey parameter.
///
/// This keeps the initial payload tiny — O(N workspaces × ~8 fields) instead of
/// O(N workspaces × M menu items × K children).
/// </summary>
public sealed class GetMyWorkspacesQueryHandler
    : IQueryHandler<GetMyWorkspacesQuery, IReadOnlyList<WorkspaceStub>>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetMyWorkspacesQueryHandler(
        IWorkspaceRepository workspaceRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _workspaceRepository = workspaceRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<WorkspaceStub>>> Handle(
        GetMyWorkspacesQuery request,
        CancellationToken ct
    )
    {
        var workspaces = await _workspaceRepository.GetAllEnabledAsync(ct);

        // Super-admins see every workspace. Tenant-scoped admins see:
        //   • Admin-type workspaces (platform admin panel)
        //   • Module-type workspaces their tenant has access to
        // For now we return all enabled workspaces and let the menu-item visibility
        // rules (enforced in GetMyMenuQueryHandler) govern what they can actually see
        // once they navigate into a workspace. This is intentional: showing the
        // workspace icon in the rail does NOT grant access to its pages.

        var stubs = workspaces
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.Key)
            .Select(w => new WorkspaceStub(
                WorkspaceId:        _idEncryption.Encrypt(w.Id),
                WorkspaceKey:       w.Key,
                WorkspaceNameEn:    w.NameEn,
                WorkspaceNameAr:    w.NameAr,
                WorkspaceIcon:      w.Icon,
                WorkspaceSortOrder: w.SortOrder,
                ColorHue:           w.ColorHue,
                ColorChroma:        w.ColorChroma,
                WorkspaceType:      w.Type.ToString()
            ))
            .ToList();

        return Result<IReadOnlyList<WorkspaceStub>>.Success((IReadOnlyList<WorkspaceStub>)stubs);
    }
}
