using Core.Infrastructure.Database;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Persistence tests for accounting periods on the isolated local SQL Server scratch database.</summary>
public sealed class AccountingPeriodsSqlServerTests
{
    private static SqlServerFinanceDbContext Context(Guid tenant)
    {
        var raw = Environment.GetEnvironmentVariable("SCRIPE_FINANCE_ISOLATED_SQLSERVER")
            ?? throw new InvalidOperationException("Isolated Finance SQL Server connection is required.");
        var parsed = new SqlConnectionStringBuilder(raw);
        if (parsed.DataSource != @"localhost\SQLEXPRESS" || parsed.InitialCatalog != "SCRIPE_FINANCE_TEST_63C5E0715E3F4ED69D4EAF537D832E01" || !parsed.IntegratedSecurity)
            throw new InvalidOperationException("The Finance integration tests require the dedicated SQL Server scratch database.");
        var options = new DbContextOptionsBuilder<SqlServerFinanceDbContext>().UseSqlServer(raw).Options;
        return new SqlServerFinanceDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer", ConnectionString = raw },
            FakeCurrentUser.Authenticated().ForTenant(tenant)
        );
    }

    [FinanceIsolatedSqlServerFact]
    public async Task PersistsArabicNamesDatesAndOverlapChecks()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var p1 = new AccountingPeriod
        {
            Id = Guid.NewGuid(),
            TenantId = tenant,
            LegalEntityId = legal,
            Code = "2026-01",
            NameEn = "January 2026",
            NameAr = "يناير 2026",
            FiscalYear = 2026,
            PeriodNumber = 1,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 1, 31),
            Status = AccountingPeriodStatus.Open,
        };

        try
        {
            await using (var write = Context(tenant))
            {
                write.AccountingPeriods.Add(p1);
                await write.SaveChangesAsync();
            }

            await using (var read = Context(tenant))
            {
                var repo = new AccountingPeriodRepository(read);
                var (items, count) = await repo.GetPagedAsync(tenant, legal, 1, 20, null, 2026, AccountingPeriodStatus.Open);
                Assert.Equal(1, count);
                Assert.Equal("يناير 2026", items[0].NameAr);
                Assert.True(await repo.HasOverlappingDatesAsync(tenant, legal, new DateOnly(2026, 1, 20), new DateOnly(2026, 2, 10)));
            }
        }
        finally
        {
            await using var cleanup = Context(tenant);
            await cleanup.AccountingPeriods.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
        }
    }
}
