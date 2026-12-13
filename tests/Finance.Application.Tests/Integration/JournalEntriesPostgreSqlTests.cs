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
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Persistence tests for journal entries on the isolated PostgreSQL cluster.</summary>
public sealed class JournalEntriesPostgreSqlTests
{
    private static PostgreSqlFinanceDbContext Context(Guid tenant, ICurrentUser? currentUser = null)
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
            currentUser ?? FakeCurrentUser.Authenticated().ForTenant(tenant)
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

    [FinanceIsolatedPostgresFact]
    public async Task PostReverseDeleteAndPeriodCloseProtectionsWorkEndToEnd()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var accCash = Guid.NewGuid();
        var accExpense = Guid.NewGuid();
        var entryId = Guid.NewGuid();
        var revId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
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
                    Code = "2026-02", NameEn = "Feb", NameAr = "فبراير",
                    FiscalYear = 2026, PeriodNumber = 2,
                    StartDate = new DateOnly(2026, 2, 1), EndDate = new DateOnly(2026, 2, 28),
                    Status = AccountingPeriodStatus.Open,
                });
                seed.AccountingAccounts.AddRange(
                    new AccountingAccount { Id = accCash, TenantId = tenant, LegalEntityId = legal, Code = "1010", NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = true },
                    new AccountingAccount { Id = accExpense, TenantId = tenant, LegalEntityId = legal, Code = "5010", NameEn = "Expense", NameAr = "مصروف", AccountType = 5, NormalBalance = 1, IsActive = true, IsPostable = true }
                );
                seed.JournalEntries.Add(new JournalEntry
                {
                    Id = entryId, TenantId = tenant, LegalEntityId = legal, AccountingPeriodId = periodId,
                    EntryNumber = "JE-PG-100", EntryDate = new DateOnly(2026, 2, 15),
                    Description = "Operating expense", CurrencyCode = "EGP",
                    Status = JournalEntryStatus.Draft, TotalDebit = 10_000m, TotalCredit = 10_000m,
                });
                seed.JournalEntryLines.AddRange(
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = entryId, LegalEntityId = legal, AccountingAccountId = accExpense, LineNumber = 1, DebitAmount = 10_000m, CreditAmount = 0m, BranchId = branchId, DepartmentId = deptId },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = entryId, LegalEntityId = legal, AccountingAccountId = accCash, LineNumber = 2, DebitAmount = 0m, CreditAmount = 10_000m, BranchId = branchId, DepartmentId = deptId }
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
                Assert.Equal("finance.periodHasUnpostedJournals", closeBlocked.Error.Message);

                var postResult = await new ApproveAndPostJournalEntryCommandHandlers(journals, periods, accounts, ids, uow, localizer, user, guard)
                    .Handle(new PostJournalEntryCommand("je-id"), CancellationToken.None);
                Assert.True(postResult.IsSuccess);

                var deleteBlocked = await new DeleteAccountingAccountCommandHandler(accounts, journals, ids, uow, localizer, user, guard)
                    .Handle(new DeleteAccountingAccountCommand("cash-id"), CancellationToken.None);
                Assert.True(deleteBlocked.IsFailure);
                Assert.Equal("finance.accountHasPostedEntries", deleteBlocked.Error.Message);

                var revHandler = new ReverseJournalEntryCommandHandler(journals, periods, accounts, ids, uow, localizer, user, guard);
                var revResult = await revHandler.Handle(new ReverseJournalEntryCommand("je-id", "Duplicate booking"), CancellationToken.None);
                Assert.True(revResult.IsSuccess);

                var doubleRev = await revHandler.Handle(new ReverseJournalEntryCommand("je-id", "Again"), CancellationToken.None);
                Assert.True(doubleRev.IsFailure);
            }

            await using (var verify = Context(tenant, user))
            {
                var orig = await verify.JournalEntries.AsNoTracking().SingleAsync(x => x.Id == entryId);
                Assert.Equal(JournalEntryStatus.Reversed, orig.Status);
                Assert.NotNull(orig.ReversedByEntryId);
                revId = orig.ReversedByEntryId!.Value;
                var reversal = await verify.JournalEntries.AsNoTracking().SingleAsync(x => x.Id == revId);
                Assert.Equal(JournalEntryStatus.Posted, reversal.Status);
                Assert.Equal(entryId, reversal.ReversalOfEntryId);
                Assert.Equal("Duplicate booking", reversal.ReversalReason);
                var revLines = await verify.JournalEntryLines.AsNoTracking().Where(x => x.JournalEntryId == revId).OrderBy(x => x.LineNumber).ToListAsync();
                Assert.Equal(2, revLines.Count);
                Assert.Equal(10_000m, revLines[0].CreditAmount);
                Assert.Equal(branchId, revLines[0].BranchId);
                Assert.Equal(deptId, revLines[0].DepartmentId);
                Assert.Equal(10_000m, revLines[1].DebitAmount);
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
