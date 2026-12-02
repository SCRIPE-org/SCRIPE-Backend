using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Entitlements.Application.Tests.Quota;

/// <summary>
/// VEN-01A. A real relational database for the quota-counter tests.
///
/// SQLite rather than a mocked repository, because the property under test is not "does the method
/// get called" but "what happens when two of them land at once" — and that only has meaning against
/// an engine that actually executes SQL. EF's InMemory provider is doubly unsuitable: it does not
/// implement <c>ExecuteUpdate</c> at all, and it has no concurrency semantics to violate.
///
/// SQLite serialises writers, but it does NOT serialise a read-then-write pair: the SELECT in a
/// read-modify-save runs outside the write lock, so overlapping callers all observe the same
/// pre-update row. That is exactly the defect being fixed (F4), which is why these tests
/// discriminate the old implementation from the new one rather than passing under both.
///
/// A shared-cache in-memory database is used so several connections can reach the same data. The
/// harness holds one connection open for its lifetime: SQLite drops an in-memory database when the
/// last connection to it closes.
/// </summary>
public sealed class QuotaCounterTestHarness : IAsyncDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly string _connectionString;

    public QuotaCounterTestHarness()
    {
        // Unique per harness so parallel test classes cannot see each other's rows.
        _connectionString = $"Data Source=file:quota-{Guid.NewGuid():N}?mode=memory&cache=shared";
        _keepAlive = new SqliteConnection(_connectionString);
        _keepAlive.Open();

        using var ctx = CreateSchemaContext();
        ctx.Database.EnsureCreated();
    }

    /// <summary>
    /// A context over the shared in-memory database, scoped to <paramref name="tenantId"/>. Each
    /// call returns a NEW context with its own connection — tests that model concurrent callers must
    /// not share a change tracker, or they would be testing EF's identity map rather than the
    /// database's behaviour.
    ///
    /// The tenant is mandatory in practice: BaseDbContext applies a global query filter of
    /// <c>e.TenantId == CurrentTenantId</c> to every entity carrying a TenantId, so a context built
    /// without an ICurrentUser sees only null-tenant rows and a seeded counter simply vanishes. That
    /// filter is production behaviour, so the harness satisfies it rather than bypassing it with
    /// IgnoreQueryFilters — these tests should run through the same tenant fence the real callers do.
    /// </summary>
    public EntitlementsDbContext CreateContext(Guid tenantId, params IInterceptor[] interceptors)
    {
        var optionsBuilder =
            new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>().UseSqlite(
                _connectionString
            );

        if (interceptors.Length > 0)
        {
            optionsBuilder.AddInterceptors(interceptors);
        }

        var options = optionsBuilder.Options;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);

        // DatabaseOptions drives the naming conventions BaseDbContext applies (SQLite is not one of
        // its known providers, so DetectProvider falls back to this value). PostgreSql is chosen
        // because it is the primary deployment target — the conventions under test are the ones
        // production will run.
        return new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            currentUser
        );
    }

    /// <summary>Schema creation only — needs no tenant, and must not depend on one.</summary>
    private EntitlementsDbContext CreateSchemaContext() => CreateContext(Guid.Empty);

    public QuotaCounterRepository CreateRepository(EntitlementsDbContext ctx) =>
        new(ctx, NullLogger<QuotaCounterRepository>.Instance);

    /// <summary>Seeds one counter row and returns its id.</summary>
    public async Task<Guid> SeedCounterAsync(
        Guid tenantId,
        string resourceType,
        int used = 0,
        int reserved = 0,
        int max = -1,
        Guid? poolRootTenantId = null,
        int poolMax = -1,
        DateTime? usagePeriodStartUtc = null
    )
    {
        await using var ctx = CreateContext(tenantId);
        var counter = new QuotaCounter
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ResourceType = resourceType,
            Used = used,
            Reserved = reserved,
            Max = max,
            PoolRootTenantId = poolRootTenantId,
            PoolMax = poolMax,
            UsagePeriodStartUtc = usagePeriodStartUtc,
        };
        ctx.QuotaCounters.Add(counter);
        await ctx.SaveChangesAsync();
        return counter.Id;
    }

    /// <summary>Reads a counter back through a fresh context, bypassing any test-side tracking.</summary>
    public async Task<QuotaCounter?> ReadAsync(Guid tenantId, string resourceType)
    {
        await using var ctx = CreateContext(tenantId);
        return await ctx
            .QuotaCounters.AsNoTracking()
            .FirstOrDefaultAsync(q => q.TenantId == tenantId && q.ResourceType == resourceType);
    }

    public async ValueTask DisposeAsync()
    {
        await _keepAlive.DisposeAsync();
    }
}
