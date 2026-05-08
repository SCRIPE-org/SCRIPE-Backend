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
        var adminTenantId = _currentUser.TenantId;

        // ── Workspace visibility rules ──────────────────────────────────────
        //
        //  Admin-type workspaces → always visible to any authenticated admin.
        //
        //  Module-type workspaces (CRM, HRMS, ERP, etc.) → only visible when
        //  the admin has an active tenant context. This prevents the primary rail
        //  from showing module icons that would lead to empty sidebar panels,
        //  since all module menu items require a tenant context.
        //
        //  Tenant context is resolved as:
        //    1. ContextTenantId (drill-down / impersonation)
        //    2. ClaimTenantId   (admin's own home tenant from JWT)
        //
        //  When a super admin drills down into a tenant, ContextTenantId is set
        //  and _currentUser.TenantId returns it — so module workspaces appear
        //  correctly during drill-down sessions.
        // ────────────────────────────────────────────────────────────────────

        var visibleWorkspaces = workspaces
            .Where(w =>
            {
                // Admin workspaces are always visible
                if (w.Type == Identity.Domain.Entities.WorkspaceType.Admin)
                    return true;

                // Module workspaces require tenant context
                if (w.Type == Identity.Domain.Entities.WorkspaceType.Module)
                    return adminTenantId.HasValue;

                // Unknown workspace types: show if tenant context exists (safe default)
                return adminTenantId.HasValue;
            });

        var stubs = visibleWorkspaces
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
