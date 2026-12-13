using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Queries;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using NSubstitute;

namespace Finance.Application.Tests.Queries;

public sealed class GetTrialBalanceQueryHandlerTests
{
    private readonly Guid tenantId = Guid.NewGuid();
    private readonly Guid legalId = Guid.NewGuid();
    private readonly Guid periodId = Guid.NewGuid();
    private readonly Guid parentAssetId = Guid.NewGuid();
    private readonly Guid cashId = Guid.NewGuid();
    private readonly Guid capId = Guid.NewGuid();
    private readonly Guid expId = Guid.NewGuid();

    private readonly IJournalEntryRepository journals = Substitute.For<IJournalEntryRepository>();
    private readonly IAccountingPeriodRepository periods = Substitute.For<IAccountingPeriodRepository>();
    private readonly IAccountingAccountRepository accounts = Substitute.For<IAccountingAccountRepository>();
    private readonly ILegalEntityReader legalEntities = Substitute.For<ILegalEntityReader>();
    private readonly ICurrentUser user = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver scope = Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ILocalizer localizer = Substitute.For<ILocalizer>();
    private readonly IIdEncryptionService ids = Substitute.For<IIdEncryptionService>();

    private GetTrialBalanceQueryHandler CreateHandler()
    {
        user.EffectiveTenantId.Returns(tenantId);
        user.HasPermission("finance.trial-balance.view").Returns(true);
        scope.HasTenantWideScopeAsync(tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        legalEntities.GetByIdAsync(tenantId, legalId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legalId, tenantId, "Co", true))));
        ids.TryDecrypt("le").Returns(legalId);
        ids.TryDecrypt("p2").Returns(periodId);
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("N"));
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        return new GetTrialBalanceQueryHandler(
            journals, periods, accounts, legalEntities, user, localizer,
            new FinanceOperationalScopeGuard(user, scope), ids, new SecureIdMapper(codec)
        );
    }

    [Fact]
    public async Task RollsUpHierarchyWithoutDoubleCountingTotalsAndReflectsReversals()
    {
        var handler = CreateHandler();
        accounts.GetAllForLegalEntityAsync(tenantId, legalId, Arg.Any<CancellationToken>()).Returns([
            new AccountingAccount { Id = parentAssetId, TenantId = tenantId, LegalEntityId = legalId, Code = "1000", NameEn = "Assets", NameAr = "الأصول", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = false },
            new AccountingAccount { Id = cashId, TenantId = tenantId, LegalEntityId = legalId, ParentAccountId = parentAssetId, Code = "1010", NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = true },
            new AccountingAccount { Id = capId, TenantId = tenantId, LegalEntityId = legalId, Code = "3010", NameEn = "Capital", NameAr = "رأس المال", AccountType = 3, NormalBalance = 2, IsActive = true, IsPostable = true },
            new AccountingAccount { Id = expId, TenantId = tenantId, LegalEntityId = legalId, Code = "5010", NameEn = "Expense", NameAr = "مصروف", AccountType = 5, NormalBalance = 1, IsActive = true, IsPostable = true },
        ]);
        periods.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(new AccountingPeriod
        {
            Id = periodId, TenantId = tenantId, LegalEntityId = legalId, Code = "2026-02", NameEn = "Feb", NameAr = "فبراير",
            FiscalYear = 2026, PeriodNumber = 2, StartDate = new DateOnly(2026, 2, 1), EndDate = new DateOnly(2026, 2, 28), Status = AccountingPeriodStatus.Closed,
        });
        journals.GetPostedAccountBalancesBeforeDateAsync(tenantId, legalId, new DateOnly(2026, 2, 1), null, null, null, Arg.Any<CancellationToken>())
            .Returns([new AccountMovementTotals(cashId, 100_000m, 0m), new AccountMovementTotals(capId, 0m, 100_000m)]);
        // Expense 10,000 + Reversal 10,000 in same period -> Cash Dr 10,000 / Cr 10,000, Expense Dr 10,000 / Cr 10,000
        journals.GetPostedPeriodAccountTotalsAsync(tenantId, legalId, new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28), null, null, Arg.Any<CancellationToken>())
            .Returns([new AccountMovementTotals(cashId, 10_000m, 10_000m), new AccountMovementTotals(expId, 10_000m, 10_000m)]);

        var res = await handler.Handle(new GetTrialBalanceQuery("le", AccountingPeriodId: "p2", IncludeHierarchy: true), CancellationToken.None);
        Assert.True(res.IsSuccess);
        Assert.True(res.Value.IsBalanced);
        Assert.Equal(100_000m, res.Value.TotalOpeningDebit);
        Assert.Equal(100_000m, res.Value.TotalOpeningCredit);
        Assert.Equal(20_000m, res.Value.TotalPeriodDebit);
        Assert.Equal(20_000m, res.Value.TotalPeriodCredit);
        Assert.Equal(100_000m, res.Value.TotalClosingDebit);
        Assert.Equal(100_000m, res.Value.TotalClosingCredit);

        var parentRow = res.Value.Rows.Single(r => r.Code == "1000");
        Assert.Equal(0, parentRow.Level);
        Assert.Equal(100_000m, parentRow.ClosingDebit);
        var cashRow = res.Value.Rows.Single(r => r.Code == "1010");
        Assert.Equal(1, cashRow.Level);
        Assert.Equal(100_000m, cashRow.ClosingDebit);
        var expRow = res.Value.Rows.Single(r => r.Code == "5010");
        Assert.Equal(0m, expRow.ClosingDebit);
        Assert.Equal(0m, expRow.ClosingCredit);
    }
}
