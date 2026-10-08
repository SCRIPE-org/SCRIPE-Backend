using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
/// Party entity
/// </summary>
public class Party : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; init; }

    public PartyType Type { get; init; }
    public string DisplayName { get; set; } =
    null!;
    public Guid? LinkedAdminId { get; set; }
    public Guid? LinkedUserId { get; set; }
}