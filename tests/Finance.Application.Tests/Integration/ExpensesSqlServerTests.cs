using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.Mapping;
using Finance.Application.Queries;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Expenses;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Real SQL Server Express end-to-end verification for Expenses Lifecycle, Posting, and Trial Balance reconciliation.</summary>
public sealed class ExpensesSqlServerTests
{
    private static SqlServerFinanceDbContext Context(Guid tenant, ICurrentUser? user = null)
    {
        var raw = Environment.GetEnvironmentVariable("SCRIPE_FINANCE_ISOLATED_SQLSERVER")
            ?? throw new InvalidOperationException("Isolated Finance SQL Server connection is required.");
        if (!raw.Contains("localhost\\SQLEXPRESS", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Isolated SQLEXPRESS target required.");
        var options = new DbContextOptionsBuilder<SqlServerFinanceDbContext>().UseSqlServer(raw).Options;
        return new SqlServerFinanceDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer", ConnectionString = raw },
            user ?? FakeCurrentUser.Authenticated().ForTenant(tenant)
        );
    }

    [FinanceIsolatedSqlServerFact]
    public async Task ExecutesExpenseLifecycleAndTrialBalanceReconciliationOnSqlServer()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var cashAccId = Guid.NewGuid();
        var expAccId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.Username.Returns("finance.ctrl@scripe.local");
        user.TenantId.Returns(tenant);
        user.EffectiveTenantId.Returns(tenant);
        user.IsAuthenticated.Returns(true);
        user.HasPermission(Arg.Any<string>()).Returns(true);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var legalReader = Substitute.For<ILegalEntityReader>();
        legalReader.GetByIdAsync(tenant, legal, Arg.Any<CancellationToken>())
            .Returns(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legal, tenant, "SCRIPE Egypt", true)));
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => c.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(c => c.ArgAt<string>(0));

        var map = new Dictionary<string, Guid>();
        string Enc(Guid g) { var k = g.ToString("N"); map[k] = g; return k; }
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(c => Enc(c.ArgAt<Guid>(0)));
        ids.TryDecrypt(Arg.Any<string>()).Returns(c =>
        {
            var s = c.ArgAt<string>(0);
            if (map.TryGetValue(s, out var g)) return (Guid?)g;
            return Guid.TryParse(s, out var parsed) ? parsed : null;
        });

        try
        {
            await using (var seed = Context(tenant, user))
            {
                await seed.Database.MigrateAsync();
                seed.AccountingPeriods.Add(new AccountingPeriod
                {
                    Id = periodId, TenantId = tenant, LegalEntityId = legal, Code = "2026-03", NameEn = "Mar 2026", NameAr = "مارس 2026",
                    FiscalYear = 2026, PeriodNumber = 3, StartDate = new DateOnly(2026, 3, 1), EndDate = new DateOnly(2026, 3, 31),
                    Status = AccountingPeriodStatus.Open,
                });
                seed.AccountingAccounts.AddRange(
                    new AccountingAccount { Id = cashAccId, TenantId = tenant, LegalEntityId = legal, Code = "1010", NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = true },
                    new AccountingAccount { Id = expAccId, TenantId = tenant, LegalEntityId = legal, Code = "5010", NameEn = "Office Expense", NameAr = "مصروفات مكتبية", AccountType = 5, NormalBalance = 1, IsActive = true, IsPostable = true }
                );
                await seed.SaveChangesAsync();
            }

            await using var db = Context(tenant, user);
            var uow = new FinanceUnitOfWork(db);
            var categories = new ExpenseCategoryRepository(db);
            var expenses = new ExpenseRepository(db);
            var accounts = new AccountingAccountRepository(db);
            var periods = new AccountingPeriodRepository(db);
            var journals = new JournalEntryRepository(db);
            var scope = new FinanceOperationalScopeGuard(user, scopeResolver);

            var catRes = await new CreateExpenseCategoryCommandHandler(categories, accounts, ids, uow, l, user, legalReader, scope)
                .Handle(new CreateExpenseCategoryCommand(Enc(legal), "OFF-SQL", "Office", "مكتب", null, null, Enc(expAccId)), CancellationToken.None);
            Assert.True(catRes.IsSuccess);

            var expRes = await new CreateExpenseCommandHandler(expenses, categories, accounts, ids, uow, l, user, legalReader, scope)
                .Handle(new CreateExpenseCommand(Enc(legal), new DateOnly(2026, 3, 20), "SQL expense", catRes.Value, "Vendor", "REF-1", "EGP", 0m, ExpensePaymentMode.PaidImmediately, Enc(cashAccId), null, null, null, [new ExpenseLineRequest(catRes.Value, Enc(expAccId), "Stationery", 5000m)]), CancellationToken.None);
            Assert.True(expRes.IsSuccess);

            var lifecycle = new ExpenseLifecycleCommandHandlers(expenses, ids, uow, l, user, scope);
            Assert.True((await lifecycle.Handle(new SubmitExpenseCommand(expRes.Value), CancellationToken.None)).IsSuccess);
            Assert.True((await lifecycle.Handle(new ApproveExpenseCommand(expRes.Value), CancellationToken.None)).IsSuccess);
            Assert.True((await new PostAndCancelExpenseCommandHandlers(expenses, journals, periods, accounts, ids, uow, l, user, scope).Handle(new PostExpenseCommand(expRes.Value, Enc(periodId), Enc(cashAccId)), CancellationToken.None)).IsSuccess);

            var codec = Substitute.For<ISecureIdCodec>();
            codec.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("N"));
            var tb = await new GetTrialBalanceQueryHandler(journals, periods, accounts, legalReader, user, l, scope, ids, new SecureIdMapper(codec))
                .Handle(new GetTrialBalanceQuery(Enc(legal), FiscalYear: 2026), CancellationToken.None);
            Assert.True(tb.IsSuccess);
            Assert.True(tb.Value.IsBalanced);
            Assert.Equal(5000m, tb.Value.TotalClosingDebit);
        }
        finally
        {
            await using var cleanup = Context(tenant, user);
            await cleanup.ExpenseHistories.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.ExpenseAttachments.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.ExpenseLines.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.Expenses.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.ExpenseCategories.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.JournalEntryLines.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.JournalEntries.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.AccountingAccounts.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.AccountingPeriods.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
        }
    }
}
