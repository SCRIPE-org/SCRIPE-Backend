using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Provider-agnostic EF Core LINQ seeder that idempotently backfills denormalized
/// <c>TenantId</c> values on Identity Tier C sovereign child tables from parent
/// <c>Users</c> and <c>CustomerAccounts</c>.
/// </summary>
public static partial class IdentityTenantBackfillSeeder
{
    private const int BatchSize = 500;

    /// <summary>
    /// Backfills missing <c>TenantId</c> values on <c>ScopeGrants</c>, <c>UserPasskeys</c>,
    /// <c>RefreshTokens</c>, <c>OtpCodes</c>, and <c>DeviceRegistrations</c>.
    /// </summary>
    public static async Task EnsureAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(logger);

        using var _ = SeedingScope.Begin();

        var scopeGrants = await BackfillBatchAsync(
            context,
            context
                .ScopeGrants.IgnoreQueryFilters()
                .Where(c =>
                    c.TenantId == null
                    && context
                        .Users.IgnoreQueryFilters()
                        .Any(p => p.Id == c.UserId && p.TenantId != null)
                )
                .OrderBy(c => c.Id),
            c => c.UserId,
            _ => null,
            (c, tenantId) => c.TenantId = tenantId,
            ct
        );

        var userPasskeys = await BackfillBatchAsync(
            context,
            context
                .UserPasskeys.IgnoreQueryFilters()
                .Where(c =>
                    c.TenantId == null
                    && context
                        .Users.IgnoreQueryFilters()
                        .Any(p => p.Id == c.UserId && p.TenantId != null)
                )
                .OrderBy(c => c.Id),
            c => c.UserId,
            _ => null,
            (c, tenantId) => c.TenantId = tenantId,
            ct
        );

        var refreshTokens = await BackfillBatchAsync(
            context,
            context
                .RefreshTokens.IgnoreQueryFilters()
                .Where(c =>
                    c.TenantId == null
                    && (
                        (
                            c.UserId != null
                            && context
                                .Users.IgnoreQueryFilters()
                                .Any(a => a.Id == c.UserId && a.TenantId != null)
                        )
                        || (
                            c.CustomerAccountId != null
                            && context
                                .CustomerAccounts.IgnoreQueryFilters()
                                .Any(u => u.Id == c.CustomerAccountId && u.TenantId != Guid.Empty)
                        )
                    )
                )
                .OrderBy(c => c.Id),
            c => c.UserId,
            c => c.CustomerAccountId,
            (c, tenantId) => c.TenantId = tenantId,
            ct
        );

        var otpCodes = await BackfillBatchAsync(
            context,
            context
                .OtpCodes.IgnoreQueryFilters()
                .Where(c =>
                    c.TenantId == null
                    && (
                        (
                            c.UserId != null
                            && context
                                .Users.IgnoreQueryFilters()
                                .Any(a => a.Id == c.UserId && a.TenantId != null)
                        )
                        || (
                            c.CustomerAccountId != null
                            && context
                                .CustomerAccounts.IgnoreQueryFilters()
                                .Any(u => u.Id == c.CustomerAccountId && u.TenantId != Guid.Empty)
                        )
                    )
                )
                .OrderBy(c => c.Id),
            c => c.UserId,
            c => c.CustomerAccountId,
            (c, tenantId) => c.TenantId = tenantId,
            ct
        );

        var deviceRegistrations = await BackfillBatchAsync(
            context,
            context
                .DeviceRegistrations.IgnoreQueryFilters()
                .Where(c =>
                    c.TenantId == null
                    && (
                        (
                            c.UserId != null
                            && context
                                .Users.IgnoreQueryFilters()
                                .Any(a => a.Id == c.UserId && a.TenantId != null)
                        )
                        || (
                            c.CustomerAccountId != null
                            && context
                                .CustomerAccounts.IgnoreQueryFilters()
                                .Any(u => u.Id == c.CustomerAccountId && u.TenantId != Guid.Empty)
                        )
                    )
                )
                .OrderBy(c => c.Id),
            c => c.UserId,
            c => c.CustomerAccountId,
            (c, tenantId) => c.TenantId = tenantId,
            ct
        );

        if (
            scopeGrants > 0
            || userPasskeys > 0
            || refreshTokens > 0
            || otpCodes > 0
            || deviceRegistrations > 0
        )
        {
            logger.LogInformation(
                "Backfilled Tier C TenantId values for Identity ({ScopeGrants} ScopeGrants, {UserPasskeys} UserPasskeys, {RefreshTokens} RefreshTokens, {OtpCodes} OtpCodes, {DeviceRegistrations} DeviceRegistrations).",
                scopeGrants,
                userPasskeys,
                refreshTokens,
                otpCodes,
                deviceRegistrations
            );
        }

        await BackfillMissingRowVersionsAndLegacyThemesAsync(context, logger, ct);
    }

    private static async Task<int> BackfillBatchAsync<TEntity>(
        IdentityDbContext context,
        IQueryable<TEntity> pendingQuery,
        Func<TEntity, Guid?> getUserId,
        Func<TEntity, Guid?> getCustomerAccountId,
        Action<TEntity, Guid> setTenantId,
        CancellationToken ct
    )
        where TEntity : class
    {
        var totalUpdated = 0;

        while (true)
        {
            var batch = await pendingQuery.Take(BatchSize).ToListAsync(ct);
            if (batch.Count == 0)
            {
                break;
            }

            var userIds = batch
                .Select(getUserId)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();
            var customerAccountIds = batch
                .Select(getCustomerAccountId)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();

            var userTenants = await LoadUserTenantsAsync(context, userIds, ct);
            var customerAccountTenants = await LoadCustomerAccountTenantsAsync(context, customerAccountIds, ct);

            var batchUpdated = 0;
            foreach (var row in batch)
            {
                var userId = getUserId(row);
                if (
                    userId.HasValue
                    && userTenants.TryGetValue(userId.Value, out var userTenantId)
                )
                {
                    setTenantId(row, userTenantId);
                    batchUpdated++;
                    continue;
                }

                var customerAccountId = getCustomerAccountId(row);
                if (customerAccountId.HasValue && customerAccountTenants.TryGetValue(customerAccountId.Value, out var customerAccountTenantId))
                {
                    setTenantId(row, customerAccountTenantId);
                    batchUpdated++;
                }
            }

            if (batchUpdated == 0)
            {
                break;
            }

            await context.SaveChangesAsync(ct);
            totalUpdated += batchUpdated;
        }

        return totalUpdated;
    }

    private static async Task<Dictionary<Guid, Guid>> LoadUserTenantsAsync(
        IdentityDbContext context,
        IReadOnlyCollection<Guid> userIds,
        CancellationToken ct
    )
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        return await context
            .Users.IgnoreQueryFilters()
            .Where(a => userIds.Contains(a.Id) && a.TenantId != null)
            .Select(a => new { a.Id, TenantId = a.TenantId!.Value })
            .ToDictionaryAsync(a => a.Id, a => a.TenantId, ct);
    }

    private static async Task<Dictionary<Guid, Guid>> LoadCustomerAccountTenantsAsync(
        IdentityDbContext context,
        IReadOnlyCollection<Guid> customerAccountIds,
        CancellationToken ct
    )
    {
        if (customerAccountIds.Count == 0)
        {
            return [];
        }

        return await context
            .CustomerAccounts.IgnoreQueryFilters()
            .Where(u => customerAccountIds.Contains(u.Id) && u.TenantId != Guid.Empty)
            .Select(u => new { u.Id, u.TenantId })
            .ToDictionaryAsync(u => u.Id, u => u.TenantId, ct);
    }
}
