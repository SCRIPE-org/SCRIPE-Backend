using Identity.Domain.Entities;

namespace Identity.Domain.Models;

/// <summary>
/// Result wrapper for single-query active role summary lookups so unit-test mocks that do not
/// stub <see cref="Interfaces.IAdminRepository.GetActiveRoleSummariesAsync"/> (<see cref="Handled"/> = <see langword="false"/>)
/// can safely fall back to <c>GetWithRolesAsync</c>, while real repositories execute one SQL round-trip.
/// </summary>
/// <param name="Handled">Whether the repository executed the single-query summary lookup.</param>
/// <param name="Admin">The lightweight administrator projection with active role summaries, or <see langword="null"/> when absent.</param>
public readonly record struct UserActiveRoleSummariesLookup(
    bool Handled,
    global::Identity.Domain.Entities.User? Admin
);
