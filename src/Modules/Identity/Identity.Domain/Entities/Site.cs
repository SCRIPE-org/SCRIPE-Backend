using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Site entity - PURE DATA CLASS.
/// </summary>
public class Site : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    [Required]
    [MaxLength(50)]
    public string Code { get; set; } = null!;

    public Guid? ParentSiteId { get; set; }

    public int HierarchyLevel { get; set; }

    [MaxLength(1000)]
    public string HierarchyPath { get; set; } = "/";

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    // Navigation
    public virtual Site? ParentSite { get; set; }
    public virtual ICollection<Site> ChildSites { get; set; } = [];
    public virtual ICollection<Role> Roles { get; set; } = [];
    public virtual ICollection<AdminRole> AdminRoles { get; set; } = [];
}
