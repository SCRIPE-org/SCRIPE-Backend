using Core.Infrastructure.Database;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Tests the Finance schema on a dedicated local SQL Server test database.</summary>
public sealed class AccountingAccountsSqlServerTests
{
    private static SqlServerFinanceDbContext Context(Guid tenant)
    {
        var raw = Environment.GetEnvironmentVariable("SCRIPE_FINANCE_ISOLATED_SQLSERVER")
            ?? throw new InvalidOperationException("Isolated Finance SQL Server connection is required.");
        var parsed = new SqlConnectionStringBuilder(raw);
        if (parsed.DataSource != @"localhost\SQLEXPRESS" || parsed.InitialCatalog != "SCRIPE_FINANCE_TEST_63C5E0715E3F4ED69D4EAF537D832E01" || !parsed.IntegratedSecurity)
            throw new InvalidOperationException("The Finance integration tests require the dedicated SQL Server scratch database.");
        var options = new DbContextOptionsBuilder<SqlServerFinanceDbContext>().UseSqlServer(raw).Options;
        return new SqlServerFinanceDbContext(options,
            new DatabaseOptions { Provider = "SqlServer", ConnectionString = raw },
            FakeCurrentUser.Authenticated().ForTenant(tenant));
    }

    private static AccountingAccount Account(Guid tenant, Guid legal, string code, Guid? parent = null) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenant, LegalEntityId = legal, Code = code,
        NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1,
        IsActive = true, IsPostable = parent.HasValue, ParentAccountId = parent,
    };

    [FinanceIsolatedSqlServerFact]
    public async Task PersistsArabicNamesAndFiltersByTenantEntityAndParent()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var root = Account(tenant, legal, "1000");
        var child = Account(tenant, legal, "1010", root.Id);
        await using (var write = Context(tenant))
        {
            write.AccountingAccounts.AddRange(root, child, Account(tenant, Guid.NewGuid(), "2000"));
            await write.SaveChangesAsync();
        }
        var userTenant = Guid.NewGuid();
        await using (var tenantB = Context(userTenant))
        {
            tenantB.AccountingAccounts.Add(Account(userTenant, legal, "3000"));
            await tenantB.SaveChangesAsync();
        }
        await using var read = Context(tenant);
        var repository = new AccountingAccountRepository(read);
        var (roots, rootCount) = await repository.GetPagedAsync(tenant, legal, 1, 20, rootsOnly: true);
        var (children, childCount) = await repository.GetPagedAsync(tenant, legal, 1, 20, parentAccountId: root.Id, isPostable: true);
        Assert.Equal(1, rootCount);
        Assert.Equal(root.Id, Assert.Single(roots).Id);
        Assert.Equal(1, childCount);
        Assert.Equal("نقدية", Assert.Single(children).NameAr);
    }

    [FinanceIsolatedSqlServerFact]
    public async Task RejectsConcurrentHierarchyUpdatesAtomically()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        await using (var seed = Context(tenant))
        {
            seed.AccountingTreeGuards.Add(new AccountingTreeGuard { Id = Guid.NewGuid(), TenantId = tenant, LegalEntityId = legal });
            await seed.SaveChangesAsync();
        }
        await using var first = Context(tenant);
        await using var second = Context(tenant);
        await new AccountingAccountRepository(first).TouchTreeGuardAsync(tenant, legal);
        await new AccountingAccountRepository(second).TouchTreeGuardAsync(tenant, legal);
        first.AccountingAccounts.Add(Account(tenant, legal, "1000"));
        second.AccountingAccounts.Add(Account(tenant, legal, "2000"));
        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        await using var read = Context(tenant);
        var (accounts, count) = await new AccountingAccountRepository(read).GetPagedAsync(tenant, legal, 1, 20);
        Assert.Equal(1, count);
        Assert.Equal("1000", Assert.Single(accounts).Code);
    }

    [FinanceIsolatedSqlServerFact]
    public async Task EnforcesCodeUniquenessWithinEachLegalEntity()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        await using (var write = Context(tenant))
        {
            write.AccountingAccounts.AddRange(Account(tenant, legal, "1000"), Account(tenant, Guid.NewGuid(), "1000"));
            await write.SaveChangesAsync();
        }
        await using var duplicate = Context(tenant);
        duplicate.AccountingAccounts.Add(Account(tenant, legal, "1000"));
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());
    }
}

public sealed class FinanceIsolatedSqlServerFactAttribute : FactAttribute
{
    public FinanceIsolatedSqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SCRIPE_FINANCE_ISOLATED_SQLSERVER")))
            Skip = "Set SCRIPE_FINANCE_ISOLATED_SQLSERVER for the dedicated local SQL Server database.";
    }
}
