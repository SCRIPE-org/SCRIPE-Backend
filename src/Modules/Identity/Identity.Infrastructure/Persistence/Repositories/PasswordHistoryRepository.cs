using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for persisting, querying, and pruning <see cref="PasswordHistory"/> entries.
/// </summary>
public sealed class PasswordHistoryRepository : IPasswordHistoryRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="PasswordHistoryRepository"/>.
    /// </summary>
    public PasswordHistoryRepository(IdentityDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetRecentHashesAsync(
        PasswordPrincipalType principalType,
        Guid principalId,
        int count,
        CancellationToken ct = default
    )
    {
        if (count <= 0)
            return [];

        using var _ = BeginPreAuth(nameof(GetRecentHashesAsync));
        return await _context
            .PasswordHistories.AsNoTracking()
            .Where(h =>
                !h.IsDeleted && h.PrincipalType == principalType && h.PrincipalId == principalId
            )
            .OrderByDescending(h => h.RecordedAtUtc)
            .ThenByDescending(h => h.Id)
            .Take(count)
            .Select(h => h.PasswordHash)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task AddAsync(PasswordHistory entry, CancellationToken ct = default)
    {
        await _context.PasswordHistories.AddAsync(entry, ct);
    }

    /// <inheritdoc />
    public async Task PruneExcessAsync(
        PasswordPrincipalType principalType,
        Guid principalId,
        int retainCount,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(PruneExcessAsync));
        var keep = Math.Max(0, retainCount);
        var toDelete = await _context
            .PasswordHistories.Where(h =>
                !h.IsDeleted && h.PrincipalType == principalType && h.PrincipalId == principalId
            )
            .OrderByDescending(h => h.RecordedAtUtc)
            .ThenByDescending(h => h.Id)
            .Skip(keep)
            .ToListAsync(ct);

        if (toDelete.Count > 0)
        {
            _context.PasswordHistories.RemoveRange(toDelete);
        }
    }

    private static IDisposable BeginPreAuth(string operation) =>
        RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            $"PasswordHistoryRepository.{operation}"
        );
}
