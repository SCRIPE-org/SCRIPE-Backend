using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository abstraction for persisting and querying <see cref="PasswordHistory"/> entries.
/// </summary>
public interface IPasswordHistoryRepository
{
    /// <summary>
    /// Returns the most recent <paramref name="count"/> password hashes for the specified principal,
    /// ordered newest-first.
    /// </summary>
    Task<IReadOnlyList<string>> GetRecentHashesAsync(
        PasswordPrincipalType principalType,
        Guid principalId,
        int count,
        CancellationToken ct = default
    );

    /// <summary>Appends a new <see cref="PasswordHistory"/> entry to the unit of work.</summary>
    Task AddAsync(PasswordHistory entry, CancellationToken ct = default);

    /// <summary>
    /// Hard-deletes history records beyond the newest <paramref name="retainCount"/> entries for a principal.
    /// </summary>
    Task PruneExcessAsync(
        PasswordPrincipalType principalType,
        Guid principalId,
        int retainCount,
        CancellationToken ct = default
    );
}
