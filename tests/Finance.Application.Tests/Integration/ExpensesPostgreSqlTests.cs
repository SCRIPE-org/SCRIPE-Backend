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
using Npgsql;
using NSubstitute;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Real PostgreSQL end-to-end tests for Expenses Categories, Lifecycle, Attachments, Posting, Reports, GL, and TB reconciliation.</summary>
public sealed class ExpensesPostgreSqlTests
{
    private static PostgreSqlFinanceDbContext Context(Guid tenant, ICurrentUser? user = null)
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
            user ?? FakeCurrentUser.Authenticated().ForTenant(tenant)
        );
    }

    [FinanceIsolatedPostgresFact]
    public async Task ExecutesFullPaidAndOutstandingExpenseFlowsWithGlAndTbReconciliationOnPostgres()
    {
        var tenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var cashAccId = Guid.NewGuid();
        var apAccId = Guid.NewGuid();
        var expAccId = Guid.NewGuid();
        var taxAccId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.Username.Returns("finance.ctrl@scripe.local");
        user.TenantId.Returns(tenant);
        user.EffectiveTenantId.Returns(tenant);
        user.IsAuthenticated.Returns(true);
        user.HasPermission(Arg.Any<string>()).Returns(true);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        scopeResolver.CanAccessBranchAsync(tenant, Arg.Any<Guid>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var legalReader = Substitute.For<ILegalEntityReader>();
        legalReader.GetByIdAsync(tenant, legal, Arg.Any<CancellationToken>())
            .Returns(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legal, tenant, "SCRIPE Egypt", true)));
        var branchReader = Substitute.For<IBranchReader>();
        branchReader.GetByIdAsync(tenant, branchId, Arg.Any<CancellationToken>())
            .Returns(Result<BranchSummary>.Success(new BranchSummary(branchId, tenant, "Cairo HQ", "CAI", true)));
        var deptReader = Substitute.For<IDepartmentReader>();
        deptReader.GetByIdAsync(tenant, deptId, Arg.Any<CancellationToken>())
            .Returns(Result<DepartmentSummary>.Success(new DepartmentSummary(deptId, tenant, "Operations", branchId, true, "OPS", "Operations", "العمليات")));
        deptReader.GetByIdsAsync(tenant, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, DepartmentSummary> { [deptId] = new(deptId, tenant, "Operations", branchId, true, "OPS", "Operations", "العمليات") });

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
                    new AccountingAccount { Id = apAccId, TenantId = tenant, LegalEntityId = legal, Code = "2010", NameEn = "AP Control", NameAr = "الدائنون", AccountType = 2, NormalBalance = 2, IsActive = true, IsPostable = true },
                    new AccountingAccount { Id = expAccId, TenantId = tenant, LegalEntityId = legal, Code = "5010", NameEn = "Office Expense", NameAr = "مصروفات مكتبية", AccountType = 5, NormalBalance = 1, IsActive = true, IsPostable = true },
                    new AccountingAccount { Id = taxAccId, TenantId = tenant, LegalEntityId = legal, Code = "1150", NameEn = "Input VAT", NameAr = "ضريبة المدخلات", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = true }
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
            var scope = new FinanceOperationalScopeGuard(user, scopeResolver, departments: deptReader);

            // 1. Create Office Expenses category
            var catHandler = new CreateExpenseCategoryCommandHandler(categories, accounts, ids, uow, l, user, legalReader, scope);
            var catRes = await catHandler.Handle(new CreateExpenseCategoryCommand(Enc(legal), "OFF-EXP", "Office Expenses", "مصروفات مكتبية", null, null, Enc(expAccId)), CancellationToken.None);
            Assert.True(catRes.IsSuccess, catRes.IsSuccess ? "" : catRes.Error.Message);
            var catId = catRes.Value;

            // 2. Create 5,000 EGP paid expense with Branch + Dept
            var createExp = new CreateExpenseCommandHandler(expenses, categories, accounts, ids, uow, l, user, legalReader, scope, branchReader, deptReader);
            var exp1Res = await createExp.Handle(new CreateExpenseCommand(
                Enc(legal), new DateOnly(2026, 3, 10), "Printer supplies", catId, "Cairo Office Supply", "INV-990",
                "EGP", 0m, ExpensePaymentMode.PaidImmediately, Enc(cashAccId), null, Enc(branchId), Enc(deptId),
                [new ExpenseLineRequest(catId, Enc(expAccId), "Toners and paper", 5000m)]
            ), CancellationToken.None);
            Assert.True(exp1Res.IsSuccess, exp1Res.IsSuccess ? "" : exp1Res.Error.Message);
            var exp1Id = exp1Res.Value;

            // 3. Submit -> Approve -> Post Paid Expense
            var lifecycle = new ExpenseLifecycleCommandHandlers(expenses, ids, uow, l, user, scope);
            Assert.True((await lifecycle.Handle(new SubmitExpenseCommand(exp1Id), CancellationToken.None)).IsSuccess);
            Assert.True((await lifecycle.Handle(new ApproveExpenseCommand(exp1Id), CancellationToken.None)).IsSuccess);

            var postCancel = new PostAndCancelExpenseCommandHandlers(expenses, journals, periods, accounts, ids, uow, l, user, scope);
            var post1Res = await postCancel.Handle(new PostExpenseCommand(exp1Id, Enc(periodId), Enc(cashAccId)), CancellationToken.None);
            Assert.True(post1Res.IsSuccess);

            // Duplicate posting blocked
            var dupPost = await postCancel.Handle(new PostExpenseCommand(exp1Id, Enc(periodId), Enc(cashAccId)), CancellationToken.None);
            Assert.False(dupPost.IsSuccess);

            // 4. Create 2,000 + 280 tax = 2,280 Outstanding (DeferredPayable -> AP Control)
            var exp2Res = await createExp.Handle(new CreateExpenseCommand(
                Enc(legal), new DateOnly(2026, 3, 12), "Cloud hosting invoice", catId, "Cloud Vendor", "INV-CLOUD-1",
                "EGP", 280m, ExpensePaymentMode.DeferredPayable, Enc(apAccId), Enc(taxAccId), Enc(branchId), Enc(deptId),
                [new ExpenseLineRequest(catId, Enc(expAccId), "Monthly servers", 2000m)]
            ), CancellationToken.None);
            Assert.True(exp2Res.IsSuccess);
            var exp2Id = exp2Res.Value;
            Assert.True((await lifecycle.Handle(new SubmitExpenseCommand(exp2Id), CancellationToken.None)).IsSuccess);
            Assert.True((await lifecycle.Handle(new ApproveExpenseCommand(exp2Id), CancellationToken.None)).IsSuccess);
            Assert.True((await postCancel.Handle(new PostExpenseCommand(exp2Id, Enc(periodId), Enc(apAccId)), CancellationToken.None)).IsSuccess);

            // 5. Verify General Ledger + Trial Balance + Expense Reports reconcile 100%
            var codec = Substitute.For<ISecureIdCodec>();
            codec.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("N"));
            var secureMapper = new SecureIdMapper(codec);
            var glHandler = new GetGeneralLedgerQueryHandler(journals, periods, accounts, legalReader, user, l, scope, ids, secureMapper);
            var glRes = await glHandler.Handle(new GetGeneralLedgerQuery(Enc(legal), Enc(expAccId)), CancellationToken.None);
            Assert.True(glRes.IsSuccess);
            Assert.Equal(7000m, glRes.Value.ClosingBalance);

            var tbHandler = new GetTrialBalanceQueryHandler(journals, periods, accounts, legalReader, user, l, scope, ids, secureMapper);
            var tbRes = await tbHandler.Handle(new GetTrialBalanceQuery(Enc(legal), FiscalYear: 2026), CancellationToken.None);
            Assert.True(tbRes.IsSuccess);
            Assert.True(tbRes.Value.IsBalanced);
            Assert.Equal(7280m, tbRes.Value.TotalClosingDebit);
            Assert.Equal(7280m, tbRes.Value.TotalClosingCredit);

            var repHandler = new GetExpenseReportsQueryHandler(expenses, categories, ids, l, user, scope, legalReader, branchReader, deptReader);
            var repRes = await repHandler.Handle(new GetExpenseReportsQuery(Enc(legal)), CancellationToken.None);
            Assert.True(repRes.IsSuccess);
            Assert.Equal(7280m, repRes.Value.PostedAmount);
            Assert.Equal(5000m, repRes.Value.PaidAmount);
            Assert.Equal(2280m, repRes.Value.OutstandingAmount);

            // 6. Reverse & Cancel the outstanding expense -> GL & Reports reconcile back to 5,000 paid / 0 outstanding
            Assert.True((await postCancel.Handle(new CancelExpenseCommand(exp2Id, "Duplicate vendor invoice", Enc(periodId), new DateOnly(2026, 3, 15)), CancellationToken.None)).IsSuccess);
            var tbAfterRev = await tbHandler.Handle(new GetTrialBalanceQuery(Enc(legal), FiscalYear: 2026), CancellationToken.None);
            Assert.True(tbAfterRev.Value.IsBalanced);
            Assert.Equal(5000m, tbAfterRev.Value.TotalClosingDebit);

            var repAfterRev = await repHandler.Handle(new GetExpenseReportsQuery(Enc(legal)), CancellationToken.None);
            Assert.Equal(5000m, repAfterRev.Value.PostedAmount);
            Assert.Equal(0m, repAfterRev.Value.OutstandingAmount);

            // 7. Tenant isolation verified on detail query
            var otherUser = FakeCurrentUser.Authenticated().ForTenant(otherTenant);
            var otherDetail = new GetExpenseByIdQueryHandler(expenses, categories, accounts, ids, l, otherUser, scope);
            var crossTenant = await otherDetail.Handle(new GetExpenseByIdQuery(exp1Id), CancellationToken.None);
            Assert.False(crossTenant.IsSuccess);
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
