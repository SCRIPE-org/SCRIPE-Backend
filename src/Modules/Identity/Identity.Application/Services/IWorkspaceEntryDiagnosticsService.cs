using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Menu;

namespace Identity.Application.Services;

/// <summary>
/// Produces SRE per-workspace entry start-page diagnostics with strict caller tenant-scope filtering.
/// </summary>
public interface IWorkspaceEntryDiagnosticsService
{
    /// <summary>
    /// Computes per-workspace entry resolution diagnostics across accessible workspaces
    /// (optionally filtered to a single <paramref name="workspaceKeyFilter"/>), redacting out-of-scope role metadata.
    /// </summary>
    IReadOnlyList<WorkspaceEntryDiagnosticDto> BuildDiagnostics(
        MenuAccessEvaluationResult evaluation,
        Guid? effectiveTenantId,
        bool isSuperAdminImmune,
        string? workspaceKeyFilter = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null
    );
}
