using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Physical construction site belonging to a contracting project, supporting GPS geofencing.
/// </summary>
public class ConstructionSite : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? NameAr { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public Guid? OrganizationSiteId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? SiteSupervisorStaffId { get; set; }
    public ConstructionSiteStatus Status { get; set; } = ConstructionSiteStatus.Active;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public int GeofenceRadiusMeters { get; set; } = 200;
    public bool RequireGeofenceCheck { get; set; } = true;
    public string TimeZone { get; set; } = "Africa/Cairo";

    public virtual HrmsProject Project { get; set; } = default!;
    public virtual StaffMember? SiteSupervisor { get; set; }
    public virtual ICollection<ProjectStaffAssignment> Assignments { get; set; } =
        new List<ProjectStaffAssignment>();
}
