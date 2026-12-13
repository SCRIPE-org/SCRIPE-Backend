using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Queries;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Real PostgreSQL projection tests for General Ledger opening, running, closing, and dimension filters.</summary>
public sealed class GeneralLedgerPostgreSqlTests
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
    public async Task ComputesOpeningMovementsRunningClosingAndExcludesDraftsOnPostgres()
    {
        var tenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var pJan = Guid.NewGuid();
        var pFeb = Guid.NewGuid();
        var cashId = Guid.NewGuid();
        var capId = Guid.NewGuid();
        var expId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenant);
        user.EffectiveTenantId.Returns(tenant);
        user.IsAuthenticated.Returns(true);
        user.HasPermission("finance.ledger.view").Returns(true);

        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var legalEntities = Substitute.For<ILegalEntityReader>();
        legalEntities.GetByIdAsync(tenant, legal, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legal, tenant, "Co", true))));
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("le").Returns(legal);
        ids.TryDecrypt("cash").Returns(cashId);
        ids.TryDecrypt("p-feb").Returns(pFeb);
        ids.TryDecrypt("br").Returns(branchId);
        ids.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("N"));

        try
        {
            await using (var seed = Context(tenant, user))
            {
                seed.AccountingPeriods.AddRange(
                    new AccountingPeriod { Id = pJan, TenantId = tenant, LegalEntityId = legal, Code = "2026-01", NameEn = "Jan", NameAr = "يناير", FiscalYear = 2026, PeriodNumber = 1, StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 1, 31), Status = AccountingPeriodStatus.Open },
                    new AccountingPeriod { Id = pFeb, TenantId = tenant, LegalEntityId = legal, Code = "2026-02", NameEn = "Feb", NameAr = "فبراير", FiscalYear = 2026, PeriodNumber = 2, StartDate = new DateOnly(2026, 2, 1), EndDate = new DateOnly(2026, 2, 28), Status = AccountingPeriodStatus.Open }
                );
                seed.AccountingAccounts.AddRange(
                    new AccountingAccount { Id = cashId, TenantId = tenant, LegalEntityId = legal, Code = "1010", NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = true },
                    new AccountingAccount { Id = capId, TenantId = tenant, LegalEntityId = legal, Code = "3010", NameEn = "Capital", NameAr = "رأس المال", AccountType = 3, NormalBalance = 2, IsActive = true, IsPostable = true },
                    new AccountingAccount { Id = expId, TenantId = tenant, LegalEntityId = legal, Code = "5010", NameEn = "Expense", NameAr = "مصروف", AccountType = 5, NormalBalance = 1, IsActive = true, IsPostable = true }
                );

                var je1 = Guid.NewGuid();
                var je2 = Guid.NewGuid();
                var jeDraft = Guid.NewGuid();
                seed.JournalEntries.AddRange(
                    new JournalEntry { Id = je1, TenantId = tenant, LegalEntityId = legal, AccountingPeriodId = pJan, EntryNumber = "JE-GL-1", EntryDate = new DateOnly(2026, 1, 10), Description = "Opening capital", CurrencyCode = "EGP", Status = JournalEntryStatus.Posted, PostedAt = DateTime.UtcNow, TotalDebit = 100_000m, TotalCredit = 100_000m },
                    new JournalEntry { Id = je2, TenantId = tenant, LegalEntityId = legal, AccountingPeriodId = pFeb, EntryNumber = "JE-GL-2", EntryDate = new DateOnly(2026, 2, 5), Description = "Rent", CurrencyCode = "EGP", Status = JournalEntryStatus.Posted, PostedAt = DateTime.UtcNow, TotalDebit = 10_000m, TotalCredit = 10_000m },
                    new JournalEntry { Id = jeDraft, TenantId = tenant, LegalEntityId = legal, AccountingPeriodId = pFeb, EntryNumber = "JE-GL-DRAFT", EntryDate = new DateOnly(2026, 2, 8), Description = "Unposted Draft", CurrencyCode = "EGP", Status = JournalEntryStatus.Draft, TotalDebit = 50_000m, TotalCredit = 50_000m }
                );
                seed.JournalEntryLines.AddRange(
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = je1, LegalEntityId = legal, AccountingAccountId = cashId, BranchId = branchId, DepartmentId = deptId, LineNumber = 1, DebitAmount = 100_000m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = je1, LegalEntityId = legal, AccountingAccountId = capId, BranchId = branchId, DepartmentId = deptId, LineNumber = 2, DebitAmount = 0m, CreditAmount = 100_000m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = je2, LegalEntityId = legal, AccountingAccountId = expId, BranchId = branchId, DepartmentId = deptId, LineNumber = 1, DebitAmount = 10_000m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = je2, LegalEntityId = legal, AccountingAccountId = cashId, BranchId = branchId, DepartmentId = deptId, LineNumber = 2, DebitAmount = 0m, CreditAmount = 10_000m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = jeDraft, LegalEntityId = legal, AccountingAccountId = cashId, BranchId = branchId, DepartmentId = deptId, LineNumber = 1, DebitAmount = 50_000m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = jeDraft, LegalEntityId = legal, AccountingAccountId = capId, BranchId = branchId, DepartmentId = deptId, LineNumber = 2, DebitAmount = 0m, CreditAmount = 50_000m }
                );
                await seed.SaveChangesAsync();
            }

            await using var read = Context(tenant, user);
            var codec = Substitute.For<ISecureIdCodec>();
            codec.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("N"));
            var handler = new GetGeneralLedgerQueryHandler(
                new JournalEntryRepository(read),
                new AccountingPeriodRepository(read),
                new AccountingAccountRepository(read),
                legalEntities,
                user,
                localizer,
                new FinanceOperationalScopeGuard(user, scope),
                ids,
                new SecureIdMapper(codec)
            );
            var res = await handler.Handle(new GetGeneralLedgerQuery("le", "cash", "p-feb", BranchId: "br"), CancellationToken.None);
            Assert.True(res.IsSuccess);
            Assert.Equal(100_000m, res.Value.OpeningBalance);
            Assert.Equal(0m, res.Value.PeriodDebitTotal);
            Assert.Equal(10_000m, res.Value.PeriodCreditTotal);
            Assert.Equal(90_000m, res.Value.ClosingBalance);
            Assert.Single(res.Value.Items);
            Assert.Equal("JE-GL-2", res.Value.Items[0].EntryNumber);
            Assert.Equal(90_000m, res.Value.Items[0].RunningBalance);
        }
        finally
        {
            await using var cleanup = Context(tenant);
            await cleanup.JournalEntryLines.IgnoreQueryFilters().Where(x => x.TenantId == tenant || x.TenantId == otherTenant).ExecuteDeleteAsync();
            await cleanup.JournalEntries.IgnoreQueryFilters().Where(x => x.TenantId == tenant || x.TenantId == otherTenant).ExecuteDeleteAsync();
            await cleanup.AccountingPeriods.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
            await cleanup.AccountingAccounts.IgnoreQueryFilters().Where(x => x.TenantId == tenant).ExecuteDeleteAsync();
        }
    }
}
