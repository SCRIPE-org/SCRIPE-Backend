using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests.TestSupport;

/// <summary>
/// Builds a real <see cref="IdentityDbContext"/> (the SQL Server subclass, chosen arbitrarily as a
/// concrete type — storage is EF Core's in-memory provider, so no SQL-Server-specific behaviour is
/// exercised) backed by <c>Microsoft.EntityFrameworkCore.InMemory</c>.
///
/// <para>
/// Mirrors <c>CustomFieldsTestDbContextFactory</c> and <c>CatalogPricingTestDbContextFactory</c>,
/// which is the established shape in this solution. The point of using a real context rather than a
/// substituted repository is the <b>ambient tenant query filter</b> from
/// <c>BaseDbContext.ApplyTenantFilters</c>: a test that mocks the repository cannot observe it, and
/// it is exactly the mechanism under test here.
/// </para>
///
/// <para>
/// WHAT THIS HARNESS CANNOT DO, stated because it bounds what the tests beside it may claim. The
/// in-memory provider does not implement <c>ExecuteUpdateAsync</c> / <c>ExecuteDeleteAsync</c>, and
/// <c>UserGroupRepository</c>'s bulk writes use both. So no test here can drive
/// <c>BulkDeleteAsync</c> or <c>BulkUpdateStatusAsync</c> end to end. What they CAN drive is the
/// tenant fence those methods now apply to their id list, which is ordinary LINQ over the real
/// filtered <c>DbSet</c> — and that fence is the whole of the fix. The untested remainder is EF's
/// own plumbing, not this codebase's logic. There is no relational test provider anywhere in this
/// solution to reach for; adding one would be its own change.
/// </para>
/// </summary>
public static class IdentityTestDbContextFactory
{
    /// <param name="tenantId">
    /// The ambient tenant. Pass null for a platform-scoped caller — that is not merely "no tenant":
    /// <c>ApplyTenantFilters</c> builds <c>TenantId == null || TenantId == CurrentTenantId</c>, so a
    /// null ambient tenant narrows every read to the platform's own rows rather than widening it to
    /// all of them.
    /// </param>
    /// <param name="databaseName">
    /// Share a name across calls to share data between two contexts, which is how a test drives one
    /// operation and then re-reads the result through a fresh context, the way production would.
    /// Defaults to a unique name so tests never see each other's rows.
    /// </param>
    public static IdentityDbContext Create(Guid? tenantId, string? databaseName = null)
    {
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(databaseName ?? Guid.NewGuid().ToString("N"))
            .Options;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        return new SqlServerIdentityDbContext(options, new DatabaseOptions(), currentUser);
    }
}
