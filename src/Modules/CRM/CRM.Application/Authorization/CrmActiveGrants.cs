using System.Linq.Expressions;
using CRM.Domain.Interfaces;

namespace CRM.Application.Authorization;

/// <summary>
/// Resolved active manager grants for an ambient caller and tenant.
/// </summary>
public sealed record CrmActiveGrants(
    IReadOnlySet<Guid> GrantedTeamIds,
    IReadOnlySet<Guid> GrantedOwnerUserIds,
    IReadOnlySet<Guid> GrantedRecordIds
)
{
    public static readonly CrmActiveGrants Empty = new(
        new HashSet<Guid>(),
        new HashSet<Guid>(),
        new HashSet<Guid>()
    );
}
