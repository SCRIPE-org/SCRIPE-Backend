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
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Real SQL Server reconciliation tests for Trial Balance balances and totals.</summary>
public sealed class TrialBalanceSqlServerTests
{
    private static SqlServerFinanceDbContext Context(Guid tenant, ICurrentUser? user = null)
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
            user ?? FakeCurrentUser.Authenticated().ForTenant(tenant)
        );
    }

    [FinanceIsolatedSqlServerFact]
    public async Task ReconcilesTrialBalanceOnSqlServer()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var cashId = Guid.NewGuid();
        var capId = Guid.NewGuid();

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

        try
        {
            await using (var seed = Context(tenant, user))
            {
                seed.AccountingPeriods.Add(new AccountingPeriod { Id = periodId, TenantId = tenant, LegalEntityId = legal, Code = "2026-05", NameEn = "May", NameAr = "مايو", FiscalYear = 2026, PeriodNumber = 5, StartDate = new DateOnly(2026, 5, 1), EndDate = new DateOnly(2026, 5, 31), Status = AccountingPeriodStatus.Open });
                seed.AccountingAccounts.AddRange(
                    new AccountingAccount { Id = cashId, TenantId = tenant, LegalEntityId = legal, Code = "1010", NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = true },
                    new AccountingAccount { Id = capId, TenantId = tenant, LegalEntityId = legal, Code = "3010", NameEn = "Capital", NameAr = "رأس المال", AccountType = 3, NormalBalance = 2, IsActive = true, IsPostable = true }
                );
                var j1 = Guid.NewGuid();
                seed.JournalEntries.Add(new JournalEntry { Id = j1, TenantId = tenant, LegalEntityId = legal, AccountingPeriodId = periodId, EntryNumber = "JE-SQL-TB", EntryDate = new DateOnly(2026, 5, 4), Description = "Capital", CurrencyCode = "EGP", Status = JournalEntryStatus.Posted, PostedAt = DateTime.UtcNow, TotalDebit = 40_000m, TotalCredit = 40_000m });
                seed.JournalEntryLines.AddRange(
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = j1, LegalEntityId = legal, AccountingAccountId = cashId, LineNumber = 1, DebitAmount = 40_000m, CreditAmount = 0m },
                    new JournalEntryLine { Id = Guid.NewGuid(), TenantId = tenant, JournalEntryId = j1, LegalEntityId = legal, AccountingAccountId = capId, LineNumber = 2, DebitAmount = 0m, CreditAmount = 40_000m }
                );
                await seed.SaveChangesAsync();
            }

            await using var read = Context(tenant, user);
            var codec = Substitute.For<ISecureIdCodec>();
            codec.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("N"));
            var res = await new GetTrialBalanceQueryHandler(
                new JournalEntryRepository(read),
                new AccountingPeriodRepository(read),
                new AccountingAccountRepository(read),
                legalEntities, user, localizer, new FinanceOperationalScopeGuard(user, scope), ids, new SecureIdMapper(codec)
            ).Handle(new GetTrialBalanceQuery("le", FiscalYear: 2026), CancellationToken.None);

            Assert.True(res.IsSuccess);
            Assert.True(res.Value.IsBalanced);
            Assert.Equal(40_000m, res.Value.TotalClosingDebit);
            Assert.Equal(40_000m, res.Value.TotalClosingCredit);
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
