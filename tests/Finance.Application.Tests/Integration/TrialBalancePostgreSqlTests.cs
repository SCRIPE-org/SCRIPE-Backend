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

/// <summary>Real PostgreSQL reconciliation tests for Trial Balance vs General Ledger and Draft exclusion.</summary>
public sealed class TrialBalancePostgreSqlTests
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
    public async Task ReconcilesTrialBalanceWithGeneralLedgerAndExcludesDraftsOnPostgres()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var cashId = Guid.NewGuid();
        var capId = Guid.NewGuid();
        var expId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenant);
        user.EffectiveTenantId.Returns(tenant);
        user.IsAuthenticated.Returns(true);
        user.HasPermission(Arg.Any<string>()).Returns(true);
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
        ids.TryDecrypt("p1").Returns(periodId);
        ids.TryDecrypt("cash").Returns(cashId);

        try
        {
            await using (var seed = Context(tenant, user))
            {
                seed.AccountingPeriods.Add(new AccountingPeriod { Id = periodId, TenantId = tenant, LegalEntityId = legal, Code = "2026-01", NameEn = "Jan", NameAr = "يناير", FiscalYear = 2026, PeriodNumber = 1, StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 1, 31), Status = AccountingPeriodStatus.Closed });
                seed.AccountingAccounts.AddRange(
                    new AccountingAccount { Id = cashId, TenantId = tenant, LegalEntityId = legal, Code = "1010", NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = true },
                    new AccountingAccount { Id = capId, TenantId = tenant, LegalEntityId = legal, Code = "3010", NameEn = "Capital", NameAr = "رأس المال", AccountType = 3, NormalBalance = 2, IsActive = true, IsPostable = true },
                    new AccountingAccount { Id = expId, TenantId = tenant, LegalEntityId = legal, Code = "5010", NameEn = "Expense", NameAr = "مصروف", AccountType = 5, NormalBalance = 1, IsActive = true, IsPostable = true }
                );
                var j1 = Guid.NewGuid();
                var j2 = Guid.NewGuid();
                var jDraft = Guid.NewGuid();
                seed.JournalEntries.AddRange(
                    new JournalEntry { Id = j1, TenantId = tenant, LegalEntityId = legal, AccountingPeriodId = periodId, EntryNumber = "JE-TB-1", EntryDate = new DateOnly(2026, 1, 5), Description = "Capital", CurrencyCode = "EGP", Status = JournalEntryStatus.Posted, PostedAt = DateTime.UtcNow, TotalDebit = 100_000m, TotalCredit = 100_000m },
                    new JournalEntry { Id = j2, TenantId = tenant, LegalEntityId = legal, AccountingPeriodId = periodId, EntryNumber = "JE-TB-2", EntryDate = new DateOnly(2026, 1, 10), Description = "Expense", CurrencyCode = "EGP", Status = JournalEntryStatus.Posted, PostedAt = DateTime.UtcNow, TotalDebit = 10_000m, TotalCredit = 10_000m },
                    new JournalEntry { Id = jDraft, TenantId = tenant, LegalEntityId = legal, AccountingPeriodId = periodId, EntryNumber = "JE-TB-DRAFT", EntryDate = new DateOnly(2026, 1, 12), Description = "Draft", CurrencyCode = "EGP", Status = JournalEntryStatus.Draft, TotalDebit = 99_999m, TotalCredit = 99_999m }
                );
                seed.JournalEntryLines.AddRange(
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = j1, LegalEntityId = legal, AccountingAccountId = cashId, LineNumber = 1, DebitAmount = 100_000m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = j1, LegalEntityId = legal, AccountingAccountId = capId, LineNumber = 2, DebitAmount = 0m, CreditAmount = 100_000m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = j2, LegalEntityId = legal, AccountingAccountId = expId, LineNumber = 1, DebitAmount = 10_000m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = j2, LegalEntityId = legal, AccountingAccountId = cashId, LineNumber = 2, DebitAmount = 0m, CreditAmount = 10_000m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = jDraft, LegalEntityId = legal, AccountingAccountId = cashId, LineNumber = 1, DebitAmount = 99_999m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = jDraft, LegalEntityId = legal, AccountingAccountId = capId, LineNumber = 2, DebitAmount = 0m, CreditAmount = 99_999m }
                );
                await seed.SaveChangesAsync();
            }

            await using var read = Context(tenant, user);
            var codec = Substitute.For<ISecureIdCodec>();
            codec.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("N"));
            var mapper = new SecureIdMapper(codec);
            var jRepo = new JournalEntryRepository(read);
            var pRepo = new AccountingPeriodRepository(read);
            var aRepo = new AccountingAccountRepository(read);
            var guard = new FinanceOperationalScopeGuard(user, scope);

            var tb = await new GetTrialBalanceQueryHandler(jRepo, pRepo, aRepo, legalEntities, user, localizer, guard, ids, mapper)
                .Handle(new GetTrialBalanceQuery("le", AccountingPeriodId: "p1"), CancellationToken.None);
            var gl = await new GetGeneralLedgerQueryHandler(jRepo, pRepo, aRepo, legalEntities, user, localizer, guard, ids, mapper)
                .Handle(new GetGeneralLedgerQuery("le", "cash", "p1"), CancellationToken.None);

            Assert.True(tb.IsSuccess);
            Assert.True(tb.Value.IsBalanced);
            Assert.Equal(110_000m, tb.Value.TotalPeriodDebit);
            Assert.Equal(110_000m, tb.Value.TotalPeriodCredit);
            Assert.Equal(100_000m, tb.Value.TotalClosingDebit);
            Assert.Equal(100_000m, tb.Value.TotalClosingCredit);

            var cashTb = tb.Value.Rows.Single(r => r.Code == "1010");
            Assert.True(gl.IsSuccess);
            Assert.Equal(gl.Value.ClosingBalance, cashTb.ClosingDebit - cashTb.ClosingCredit);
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
