using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="AdminWorkspaceEntryPreference"/>.
/// </summary>
public class AdminWorkspaceEntryPreferenceRepository : IAdminWorkspaceEntryPreferenceRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminWorkspaceEntryPreferenceRepository"/>.
    /// </summary>
    public AdminWorkspaceEntryPreferenceRepository(IdentityDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserWorkspaceEntryPreference>> GetByAdminAndContextAsync(
        Guid adminId,
        string contextKey,
        CancellationToken ct = default
    )
    {
        var normalized = UserWorkspaceEntryPreference.NormalizeContextKey(contextKey);
        return await _context
            .AdminWorkspaceEntryPreferences.AsNoTracking()
            .Include(p => p.Workspace)
            .Include(p => p.MenuItem)
            .Where(p => p.AdminId == adminId && p.ContextKey == normalized && !p.IsDeleted)
            .OrderBy(p => p.WorkspaceId)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserWorkspaceEntryPreference>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await _context
            .AdminWorkspaceEntryPreferences.AsNoTracking()
            .Include(p => p.Workspace)
            .Include(p => p.MenuItem)
            .Where(p => p.AdminId == adminId && !p.IsDeleted)
            .OrderBy(p => p.ContextKey)
            .ThenBy(p => p.WorkspaceId)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<UserWorkspaceEntryPreference?> GetAsync(
        Guid adminId,
        string contextKey,
        Guid workspaceId,
        CancellationToken ct = default
    )
    {
        var normalized = UserWorkspaceEntryPreference.NormalizeContextKey(contextKey);
        return await _context.AdminWorkspaceEntryPreferences.FirstOrDefaultAsync(
            p =>
                p.AdminId == adminId
                && p.ContextKey == normalized
                && p.WorkspaceId == workspaceId
                && !p.IsDeleted,
            ct
        );
    }

    /// <inheritdoc />
    public async Task<UserWorkspaceEntryPreference?> GetIncludingDeletedAsync(
        Guid adminId,
        string contextKey,
        Guid workspaceId,
        CancellationToken ct = default
    )
    {
        var normalized = UserWorkspaceEntryPreference.NormalizeContextKey(contextKey);
        return await _context.AdminWorkspaceEntryPreferences.FirstOrDefaultAsync(
            p => p.AdminId == adminId && p.ContextKey == normalized && p.WorkspaceId == workspaceId,
            ct
        );
    }

    /// <inheritdoc />
    public async Task AddAsync(
        UserWorkspaceEntryPreference preference,
        CancellationToken ct = default
    )
    {
        await _context.AdminWorkspaceEntryPreferences.AddAsync(preference, ct);
    }

    /// <inheritdoc />
    public void Remove(UserWorkspaceEntryPreference preference)
    {
        _context.AdminWorkspaceEntryPreferences.Remove(preference);
    }
}
