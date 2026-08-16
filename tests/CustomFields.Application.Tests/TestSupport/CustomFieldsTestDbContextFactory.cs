using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CustomFields.Application.Tests.TestSupport;

/// <summary>
/// Builds a real <see cref="CustomFieldsDbContext"/> (the SQL Server provider subclass, chosen
/// arbitrarily as a concrete type — the actual storage is EF Core's in-memory provider, so no
/// SQL-Server-specific behavior is exercised) backed by <c>Microsoft.EntityFrameworkCore.InMemory</c>.
///
/// This exercises the REAL EF configurations (entity shape, the ambient tenant query filter from
/// <c>BaseDbContext.ApplyTenantFilters</c>) rather than only mocking <c>ICustomFieldRepository</c> —
/// mirrors <c>CatalogPricingTestDbContextFactory</c>. Each call gets an isolated named database so
/// tests never see each other's data.
/// </summary>
public static class CustomFieldsTestDbContextFactory
{
    public static CustomFieldsDbContext Create(Guid? tenantId, string? databaseName = null)
    {
        var options = new DbContextOptionsBuilder<SqlServerCustomFieldsDbContext>()
            .UseInMemoryDatabase(databaseName ?? Guid.NewGuid().ToString("N"))
            .Options;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        return new SqlServerCustomFieldsDbContext(options, new DatabaseOptions(), currentUser);
    }
}
