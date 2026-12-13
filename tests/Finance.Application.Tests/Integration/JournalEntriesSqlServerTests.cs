using Core.Infrastructure.Database;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Persistence tests for journal entries on the isolated local SQL Server scratch database.</summary>
public sealed class JournalEntriesSqlServerTests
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
    public async Task PersistsJournalEntryAndInPlaceLineReplacement()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var entryId = Guid.NewGuid();
        var accA = Guid.NewGuid();
        var accB = Guid.NewGuid();

        try
        {
            await using (var write = Context(tenant))
            {
                var repo = new JournalEntryRepository(write);
                await repo.AddAsync(new JournalEntry
                {
                    Id = entryId,
                    TenantId = tenant,
                    LegalEntityId = legal,
                    AccountingPeriodId = Guid.NewGuid(),
                    EntryNumber = "JE-SQL-1",
                    EntryDate = new DateOnly(2026, 1, 5),
                    Description = "قيد اختباري",
                    CurrencyCode = "EGP",
                    Status = JournalEntryStatus.Draft,
                    TotalDebit = 200m,
                    TotalCredit = 200m,
                });
                await repo.AddLinesAsync([
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = entryId, LegalEntityId = legal, AccountingAccountId = accA, LineNumber = 1, DebitAmount = 200m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = entryId, LegalEntityId = legal, AccountingAccountId = accB, LineNumber = 2, DebitAmount = 0m, CreditAmount = 200m },
                ]);
                await write.SaveChangesAsync();
            }

            await using (var update = Context(tenant))
            {
                var repo = new JournalEntryRepository(update);
                await repo.ReplaceLinesAsync(tenant, entryId, [
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = entryId, LegalEntityId = legal, AccountingAccountId = accA, LineNumber = 1, DebitAmount = 350m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = entryId, LegalEntityId = legal, AccountingAccountId = accB, LineNumber = 2, DebitAmount = 0m, CreditAmount = 350m },
                ]);
                await update.SaveChangesAsync();
            }

            await using (var read = Context(tenant))
            {
                var lines = await new JournalEntryRepository(read).GetLinesAsync(tenant, entryId);
                Assert.Equal(2, lines.Count);
                Assert.Equal(350m, lines[0].DebitAmount);
            }
        }
        finally
        {
            await using var cleanup = Context(tenant);
            await cleanup.JournalEntryLines.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.JournalEntries.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
        }
    }
}
