using Core.Infrastructure.Database;
using Finance.Application.Abstractions;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Persistence tests for journal entries on the isolated PostgreSQL cluster.</summary>
public sealed class JournalEntriesPostgreSqlTests
{
    private static PostgreSqlFinanceDbContext Context(Guid tenant)
    {
        var raw = Environment.GetEnvironmentVariable("SCRIPE_FINANCE_ISOLATED_POSTGRESQL")
            ?? throw new InvalidOperationException("Isolated Finance PostgreSQL connection is required.");
        var parsed = new NpgsqlConnectionStringBuilder(raw);
        if (parsed.Host != "127.0.0.1" || parsed.Port != 55439 || parsed.Database != "postgres" || parsed.Username != "scripe_test")
            throw new InvalidOperationException("The Finance integration tests require the dedicated local scratch cluster.");
        var options = new DbContextOptionsBuilder<PostgreSqlFinanceDbContext>().UseNpgsql(raw).Options;
        return new PostgreSqlFinanceDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = raw },
            FakeCurrentUser.Authenticated().ForTenant(tenant)
        );
    }

    [FinanceIsolatedPostgresFact]
    public async Task PersistsJournalEntryLinesReplacesDraftLinesAndIsolatesTenants()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var legalA = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var accCash = Guid.NewGuid();
        var accRev = Guid.NewGuid();
        var entryId = Guid.NewGuid();

        try
        {
            await using (var write = Context(tenantA))
            {
                var repo = new JournalEntryRepository(write);
                await repo.AddAsync(new JournalEntry
                {
                    Id = entryId,
                    TenantId = tenantA,
                    LegalEntityId = legalA,
                    AccountingPeriodId = periodId,
                    EntryNumber = "JE-001",
                    EntryDate = new DateOnly(2026, 1, 10),
                    Description = "تحصيل نقدي",
                    CurrencyCode = "EGP",
                    Status = JournalEntryStatus.Draft,
                    TotalDebit = 500m,
                    TotalCredit = 500m,
                });
                await repo.AddLinesAsync([
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenantA, JournalEntryId = entryId, LegalEntityId = legalA, AccountingAccountId = accCash, LineNumber = 1, Description = "مدين", DebitAmount = 500m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenantA, JournalEntryId = entryId, LegalEntityId = legalA, AccountingAccountId = accRev, LineNumber = 2, Description = "دائن", DebitAmount = 0m, CreditAmount = 500m },
                ]);
                await write.SaveChangesAsync();
            }

            await using (var update = Context(tenantA))
            {
                var repo = new JournalEntryRepository(update);
                await repo.ReplaceLinesAsync(tenantA, entryId, [
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenantA, JournalEntryId = entryId, LegalEntityId = legalA, AccountingAccountId = accCash, LineNumber = 1, Description = "سطر 1", DebitAmount = 750m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenantA, JournalEntryId = entryId, LegalEntityId = legalA, AccountingAccountId = accRev, LineNumber = 2, Description = "سطر 2", DebitAmount = 0m, CreditAmount = 750m },
                ]);
                await update.SaveChangesAsync();
            }

            await using (var readA = Context(tenantA))
            {
                var repo = new JournalEntryRepository(readA);
                var lines = await repo.GetLinesAsync(tenantA, entryId);
                Assert.Equal(2, lines.Count);
                Assert.Equal(750m, lines[0].DebitAmount);
                Assert.True(await repo.HasLinesForAccountAsync(tenantA, accCash));
                Assert.False(await repo.HasPostedLinesForAccountAsync(tenantA, accCash));
            }

            await using (var readB = Context(tenantB))
            {
                Assert.Null(await readB.JournalEntries.SingleOrDefaultAsync(x => x.Id == entryId));
            }
        }
        finally
        {
            await using var cleanup = Context(tenantA);
            await cleanup.JournalEntryLines.IgnoreQueryFilters().Where(x => x.TenantId == tenantA || x.TenantId == tenantB).ExecuteDeleteAsync();
            await cleanup.JournalEntries.IgnoreQueryFilters().Where(x => x.TenantId == tenantA || x.TenantId == tenantB).ExecuteDeleteAsync();
        }
    }
}
