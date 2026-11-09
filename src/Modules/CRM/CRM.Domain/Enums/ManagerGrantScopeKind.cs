using CRM.Domain.Entities;

namespace CRM.Domain.Enums;

/// <summary>
/// Scope kind for explicit CrmRecordManagerGrant under D4/B visibility.
/// </summary>
public enum ManagerGrantScopeKind
{
    /// <summary>
    /// Grant visibility over all records belonging to a specific target team.
    /// </summary>
    Team = 1,

    /// <summary>
    /// Grant visibility over all records owned by a specific target user.
    /// </summary>
    OwnerUser = 2,

    /// <summary>
    /// Grant visibility over a specific individual record.
    /// </summary>
    Record = 3,
}
