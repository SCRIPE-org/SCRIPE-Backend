using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Repositories;
using OrganizationCore.Infrastructure.Services;
using TestCommon.Authorization;

namespace OrganizationCore.Application.Tests.Services;

/// <summary>Verifies the cross-module legal entity reader against the disposable local cluster.</summary>
public sealed class LegalEntityReaderPostgreSqlTests
{
    private static PostgreSqlOrganizationCoreDbContext Context(Guid tenant)
    {
        var raw = Environment.GetEnvironmentVariable("SCRIPE_FINANCE_ISOLATED_POSTGRESQL")
            ?? throw new InvalidOperationException("Isolated Finance PostgreSQL connection is required.");
        var parsed = new NpgsqlConnectionStringBuilder(raw);
        if (parsed.Host != "127.0.0.1" || parsed.Port != 55439 || parsed.Database != "postgres" || parsed.Username != "scripe_test")
            throw new InvalidOperationException("The test requires the dedicated local scratch cluster.");
        var options = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>().UseNpgsql(raw).Options;
        return new PostgreSqlOrganizationCoreDbContext(options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = raw },
            FakeCurrentUser.Authenticated().ForTenant(tenant));
    }

    [LegalEntityIsolatedPostgresFact]
    public async Task ReaderReturnsOnlyTheOwningTenantEntity()
    {
        var tenant = Guid.NewGuid();
        var foreignTenant = Guid.NewGuid();
        var id = Guid.NewGuid();
        await using (var write = Context(tenant))
        {
            write.LegalEntities.Add(new LegalEntity { Id = id, TenantId = tenant, Name = "Entity", Country = "EG", IsActive = true });
            await write.SaveChangesAsync();
        }
        await using (var ownContext = Context(tenant))
        {
            var reader = new LegalEntityReader(new LegalEntityRepository(ownContext));
            var own = await reader.GetByIdAsync(tenant, id);
            Assert.True(own.IsSuccess);
            Assert.Equal(id, own.Value.Id);
            Assert.True(own.Value.IsActive);
        }
        await using var foreignContext = Context(foreignTenant);
        var foreign = await new LegalEntityReader(new LegalEntityRepository(foreignContext)).GetByIdAsync(foreignTenant, id);
        Assert.True(foreign.IsFailure);
    }
}

public sealed class LegalEntityIsolatedPostgresFactAttribute : FactAttribute
{
    public LegalEntityIsolatedPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SCRIPE_FINANCE_ISOLATED_POSTGRESQL")))
            Skip = "Set SCRIPE_FINANCE_ISOLATED_POSTGRESQL for the dedicated disposable local cluster.";
    }
}
