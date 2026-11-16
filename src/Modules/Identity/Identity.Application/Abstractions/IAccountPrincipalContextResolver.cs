using Identity.Application.DTOs.Account;
using Identity.Domain.Entities;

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
        Admin admin,
        CancellationToken ct = default
    );
}
