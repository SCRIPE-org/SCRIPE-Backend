using CatalogPricing.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CatalogPricing.Application.Tests.TestSupport;

/// <summary>
/// Builds a real <see cref="CatalogPricingDbContext"/> (the SQL Server provider subclass, chosen
/// arbitrarily as a concrete type — the actual storage is EF Core's in-memory provider, so no
/// SQL-Server-specific behavior is exercised) backed by <c>Microsoft.EntityFrameworkCore.InMemory</c>.
///
/// This exercises the REAL EF configurations (entity shape, the ambient tenant query filter from
/// <c>BaseDbContext.ApplyTenantFilters</c>) rather than only mocking <c>IRepository</c> interfaces —
/// no Docker, no external process, no network (Decision Register D-06's deferral is about live
/// SQL Server/PostgreSQL/Oracle/Testcontainers execution, not this in-process provider). Each call
/// gets an isolated named database so tests never see each other's data.
///
/// Known limitation: EF Core's in-memory provider does not enforce relational constructs it has no
/// concept of (unique indexes as hard constraints, column length/precision, provider-specific SQL
/// types). Tests here therefore verify repository CRUD behavior and the tenant filter — which are
/// real EF Core query-pipeline behavior the in-memory provider does execute — not DB-level
/// uniqueness enforcement, which the generated migrations already demonstrate structurally (see the
/// migration inspection recorded in the work-package report).
/// </summary>
public static class CatalogPricingTestDbContextFactory
{
    /// <summary>
    /// Creates a fresh, isolated in-memory-backed context whose ambient tenant filter is scoped to
    /// <paramref name="tenantId"/> (or unscoped/global when null, matching a system admin with no
    /// tenant drill-down per <c>BaseDbContext.CurrentTenantId</c>'s own doc comment).
    /// </summary>
    public static CatalogPricingDbContext Create(Guid? tenantId, string? databaseName = null)
    {
        var options = new DbContextOptionsBuilder<SqlServerCatalogPricingDbContext>()
            .UseInMemoryDatabase(databaseName ?? Guid.NewGuid().ToString("N"))
            .Options;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        return new SqlServerCatalogPricingDbContext(options, new DatabaseOptions(), currentUser);
    }

    /// <summary>
    /// Creates a second handle onto the SAME in-memory database as an earlier <see cref="Create"/>
    /// call (pass its <paramref name="databaseName"/> back in) but scoped to a different tenant —
    /// the shape a tenant-isolation test needs: write under tenant A, read under tenant B.
    /// </summary>
    public static CatalogPricingDbContext CreateForExistingDatabase(
        string databaseName,
        Guid? tenantId
    ) => Create(tenantId, databaseName);
}
