namespace CRM.Domain.Interfaces;

/// <summary>
/// Mandatory interface for CRM entities subject to D4/B object, team, and manager grant visibility.
/// </summary>
public interface ICrmScopedRecord
{
    Guid Id { get; }
    Guid? TenantId { get; }
    bool IsDeleted { get; }
    Guid? OwnerUserId { get; }
    Guid? OwnerTeamId { get; }
}
