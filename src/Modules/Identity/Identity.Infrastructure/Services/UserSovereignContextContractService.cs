using Core.Application.Abstractions;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Default implementation of <see cref="IUserSovereignContextContract"/> backed by <see cref="IdentityDbContext"/>.
/// </summary>
public sealed class UserSovereignContextContractService : IUserSovereignContextContract
{
    private readonly IdentityDbContext _dbContext;

    /// <summary>
    /// Initializes a new instance of <see cref="UserSovereignContextContractService"/>.
    /// </summary>
    public UserSovereignContextContractService(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<UserSovereignContextDto?> GetUserContextAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        var user = await _dbContext
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.Id == userId && !a.IsDeleted)
            .Select(a => new
            {
                a.Id,
                a.TenantId,
                a.FirstName,
                a.LastName,
                a.Username,
                a.Email,
                a.StaffCode,
                a.ActiveBranchName,
                a.IsAvailableForOperations,
            })
            .FirstOrDefaultAsync(ct);

        if (user is null)
            return null;

        var pref = await _dbContext
            .UserPreferences.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.UserId == userId && !p.IsDeleted)
            .Select(p => new { p.OperatingTimezone, p.LanguageCode })
            .FirstOrDefaultAsync(ct);

        var fullName = $"{user.FirstName} {user.LastName}".Trim();
        if (string.IsNullOrWhiteSpace(fullName))
            fullName = user.Username;

        return new UserSovereignContextDto(
            user.Id,
            user.TenantId,
            fullName,
            user.Email,
            user.StaffCode,
            user.ActiveBranchName,
            user.IsAvailableForOperations,
            pref?.OperatingTimezone ?? "Africa/Cairo",
            pref?.LanguageCode ?? "en"
        );
    }
}
