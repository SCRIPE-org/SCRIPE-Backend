using Identity.Application.DTOs.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Abstractions;

/// <summary>
/// Resolves canonical <see cref="AccountPrincipalContextDto"/> separation metadata across
/// Account Context, Dossier, Plan, and Governance surfaces without duplicating boundary logic.
/// </summary>
public interface IAccountPrincipalContextResolver
{
    /// <summary>
    /// Computes canonical principal context for the supplied administrator entity.
    /// </summary>
    Task<AccountPrincipalContextDto> ResolveAsync(
        global::Identity.Domain.Entities.User admin,
        CancellationToken ct = default
    );

    /// <summary>
    /// Computes canonical principal context reusing caller-loaded club memberships to avoid
    /// duplicate database queries within the same request handler.
    /// </summary>
    Task<AccountPrincipalContextDto> ResolveAsync(
        global::Identity.Domain.Entities.User admin,
        IReadOnlyList<UserClubMembershipReadModel>? prefetchedMemberships,
        CancellationToken ct = default
    ) => ResolveAsync(admin, ct);
}
