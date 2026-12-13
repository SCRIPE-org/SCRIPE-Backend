using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Persistence tests for journal entries on the isolated local SQL Server scratch database.</summary>
public sealed class JournalEntriesSqlServerTests
{
    private static SqlServerFinanceDbContext Context(Guid tenant, ICurrentUser? currentUser = null)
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
            currentUser ?? FakeCurrentUser.Authenticated().ForTenant(tenant)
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

    [FinanceIsolatedSqlServerFact]
    public async Task PostReverseDeleteAndPeriodCloseProtectionsWorkEndToEnd()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var accCash = Guid.NewGuid();
        var accExpense = Guid.NewGuid();
        var entryId = Guid.NewGuid();
        var actorId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenant);
        user.EffectiveTenantId.Returns(tenant);
        user.Id.Returns(actorId);
        user.IsAuthenticated.Returns(true);
        user.HasPermission(Arg.Any<string>()).Returns(true);

        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("period-id").Returns(periodId);
        ids.TryDecrypt("cash-id").Returns(accCash);
        ids.TryDecrypt("je-id").Returns(entryId);
        ids.Encrypt(Arg.Any<Guid>()).Returns("rev-id");

        try
        {
            await using (var seed = Context(tenant, user))
            {
                seed.AccountingPeriods.Add(new AccountingPeriod
                {
                    Id = periodId, TenantId = tenant, LegalEntityId = legal,
                    Code = "2026-03", NameEn = "Mar", NameAr = "مارس",
                    FiscalYear = 2026, PeriodNumber = 3,
                    StartDate = new DateOnly(2026, 3, 1), EndDate = new DateOnly(2026, 3, 31),
                    Status = AccountingPeriodStatus.Open,
                });
                seed.AccountingAccounts.AddRange(
                    new AccountingAccount { Id = accCash, TenantId = tenant, LegalEntityId = legal, Code = "1010", NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = true },
                    new AccountingAccount { Id = accExpense, TenantId = tenant, LegalEntityId = legal, Code = "5010", NameEn = "Expense", NameAr = "مصروف", AccountType = 5, NormalBalance = 1, IsActive = true, IsPostable = true }
                );
                seed.JournalEntries.Add(new JournalEntry
                {
                    Id = entryId, TenantId = tenant, LegalEntityId = legal, AccountingPeriodId = periodId,
                    EntryNumber = "JE-SQL-100", EntryDate = new DateOnly(2026, 3, 15),
                    Description = "SQL Expense", CurrencyCode = "EGP",
                    Status = JournalEntryStatus.Draft, TotalDebit = 5000m, TotalCredit = 5000m,
                });
                seed.JournalEntryLines.AddRange(
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = entryId, LegalEntityId = legal, AccountingAccountId = accExpense, LineNumber = 1, DebitAmount = 5000m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = entryId, LegalEntityId = legal, AccountingAccountId = accCash, LineNumber = 2, DebitAmount = 0m, CreditAmount = 5000m }
                );
                await seed.SaveChangesAsync();
            }

            await using (var ctx = Context(tenant, user))
            {
                var journals = new JournalEntryRepository(ctx);
                var periods = new AccountingPeriodRepository(ctx);
                var accounts = new AccountingAccountRepository(ctx);
                var uow = new FinanceUnitOfWork(ctx);
                var guard = new FinanceOperationalScopeGuard(user, scope);

                var closeBlocked = await new TransitionAccountingPeriodCommandHandler(periods, journals, ids, uow, localizer, user, guard)
                    .Handle(new CloseAccountingPeriodCommand("period-id"), CancellationToken.None);
                Assert.True(closeBlocked.IsFailure);

                var postResult = await new ApproveAndPostJournalEntryCommandHandlers(journals, periods, accounts, ids, uow, localizer, user, guard)
                    .Handle(new PostJournalEntryCommand("je-id"), CancellationToken.None);
                Assert.True(postResult.IsSuccess);

                var deleteBlocked = await new DeleteAccountingAccountCommandHandler(accounts, journals, ids, uow, localizer, user, guard)
                    .Handle(new DeleteAccountingAccountCommand("cash-id"), CancellationToken.None);
                Assert.True(deleteBlocked.IsFailure);

                var revResult = await new ReverseJournalEntryCommandHandler(journals, periods, accounts, ids, uow, localizer, user, guard)
                    .Handle(new ReverseJournalEntryCommand("je-id", "SQL Reversal"), CancellationToken.None);
                Assert.True(revResult.IsSuccess);
            }
        }
        finally
        {
            await using var cleanup = Context(tenant);
            await cleanup.JournalEntryLines.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.JournalEntries.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.AccountingPeriods.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.AccountingAccounts.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
        }
    }
}
