using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Common;

/// <summary>
/// Enforces construction-site scoped permissions for site supervisors and foremen.
/// Users with <c>hrms-projects.manage-all-sites</c> or tenant super-admin role bypass site filtering;
/// otherwise access is restricted to sites where the user's linked StaffMember is the site supervisor,
/// project manager, or actively assigned to the site/project.
/// </summary>
public static class HrmsSiteScopeHelper
{
    public const string ManageAllSitesPermission = "hrms-projects.manage-all-sites";

    public static bool HasAllSitesAccess(ICurrentUser currentUser) =>
        currentUser.HasPermission(ManageAllSitesPermission)
        || currentUser.Roles.Any(r =>
            r.Equals("SYSTEM_SUPER_ADMIN", StringComparison.OrdinalIgnoreCase)
            || r.EndsWith("_SA", StringComparison.OrdinalIgnoreCase)
        );

    public static async Task<Result> EnsureCanAccessSiteAsync(
        Guid siteId,
        ICurrentUser currentUser,
        IConstructionSiteRepository siteRepo,
        IProjectStaffAssignmentRepository assignmentRepo,
        IStaffMemberRepository staffRepo,
        CancellationToken ct = default
    )
    {
        if (HasAllSitesAccess(currentUser)) return Result.Success();

        var site = await siteRepo.GetByIdAsync(siteId, ct);
        if (site is null || site.TenantId != currentUser.TenantId)
            return Error.NotFound("SiteNotFound", "Construction site not found.");

        if (!currentUser.Id.HasValue || currentUser.Id.Value == Guid.Empty || !currentUser.TenantId.HasValue)
            return Error.Forbidden("SiteAccessDenied", "You are not authorized to access this construction site.");

        var allStaff = await staffRepo.GetByIdentityUserIdAsync(currentUser.TenantId.Value, currentUser.Id.Value, ct);
        if (allStaff is null)
            return Error.Forbidden(
                "SiteAccessDenied",
                "Site-scoped access denied: no active employee profile is linked to your account for this construction site."
            );

        if (site.SiteSupervisorStaffId == allStaff.Id || site.Project?.ProjectManagerStaffId == allStaff.Id)
            return Result.Success();

        var assignments = await assignmentRepo.ListAsync(projectId: site.ProjectId, activeOnly: true, ct: ct);
        bool assigned = assignments.Any(a =>
            a.StaffMemberId == allStaff.Id
            && a.IsActive
            && (!a.ConstructionSiteId.HasValue || a.ConstructionSiteId == site.Id)
        );

        return assigned
            ? Result.Success()
            : Error.Forbidden(
                "SiteAccessDenied",
                "Site-scoped access denied: you are not assigned to manage this construction site."
            );
    }
}
