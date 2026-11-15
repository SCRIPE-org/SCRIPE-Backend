using Core.Application.Abstractions;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.CrossModule;

/// <summary>
/// Default implementation of <see cref="IAdminSovereignContextContract"/> backed by <see cref="IdentityDbContext"/>.
/// </summary>
public sealed class AdminSovereignContextContractService : IAdminSovereignContextContract
{
    private readonly IdentityDbContext _dbContext;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminSovereignContextContractService"/>.
    /// </summary>
    public AdminSovereignContextContractService(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<AdminSovereignContextDto?> GetAdminContextAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var admin = await _dbContext
            .Admins.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.Id == adminId && !a.IsDeleted)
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

        if (admin is null)
            return null;

        var pref = await _dbContext
            .AdminPreferences.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.AdminId == adminId && !p.IsDeleted)
            .Select(p => new { p.OperatingTimezone, p.LanguageCode })
            .FirstOrDefaultAsync(ct);

        var fullName = $"{admin.FirstName} {admin.LastName}".Trim();
        if (string.IsNullOrWhiteSpace(fullName))
            fullName = admin.Username;

        return new AdminSovereignContextDto(
            admin.Id,
            admin.TenantId,
            fullName,
            admin.Email,
            admin.StaffCode,
            admin.ActiveBranchName,
            admin.IsAvailableForOperations,
            pref?.OperatingTimezone ?? "Africa/Cairo",
            pref?.LanguageCode ?? "en"
        );
    }
}
