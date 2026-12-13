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

public sealed class GetGeneralLedgerQueryHandlerTests
{
    private readonly Guid tenantId = Guid.NewGuid();
    private readonly Guid legalId = Guid.NewGuid();
    private readonly Guid cashId = Guid.NewGuid();
    private readonly Guid capId = Guid.NewGuid();
    private readonly Guid periodId = Guid.NewGuid();
    private readonly Guid branchId = Guid.NewGuid();

    private readonly IJournalEntryRepository journals = Substitute.For<IJournalEntryRepository>();
    private readonly IAccountingPeriodRepository periods = Substitute.For<IAccountingPeriodRepository>();
    private readonly IAccountingAccountRepository accounts = Substitute.For<IAccountingAccountRepository>();
    private readonly ILegalEntityReader legalEntities = Substitute.For<ILegalEntityReader>();
    private readonly ICurrentUser user = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver scope = Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ILocalizer localizer = Substitute.For<ILocalizer>();
    private readonly IIdEncryptionService ids = Substitute.For<IIdEncryptionService>();

    private GetGeneralLedgerQueryHandler CreateHandler()
    {
        user.EffectiveTenantId.Returns(tenantId);
        user.HasPermission("finance.ledger.view").Returns(true);
        scope.HasTenantWideScopeAsync(tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        legalEntities.GetByIdAsync(tenantId, legalId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legalId, tenantId, "Co", true))));
        ids.TryDecrypt("le").Returns(legalId);
        ids.TryDecrypt("cash").Returns(cashId);
        ids.TryDecrypt("cap").Returns(capId);
        ids.TryDecrypt("p1").Returns(periodId);
        ids.TryDecrypt("br").Returns(branchId);
        ids.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("N"));
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("N"));
        return new GetGeneralLedgerQueryHandler(
            journals,
            periods,
            accounts,
            legalEntities,
            user,
            localizer,
            new FinanceOperationalScopeGuard(user, scope),
            ids,
            new SecureIdMapper(codec)
        );
    }

    [Fact]
    public async Task ComputesSignedOpeningRunningAndClosingBalancesForDebitAndCreditAccounts()
    {
        var handler = CreateHandler();
        accounts.GetByIdAsync(cashId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = cashId, TenantId = tenantId, LegalEntityId = legalId,
            Code = "1010", NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = true,
        });
        periods.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(new AccountingPeriod
        {
            Id = periodId, TenantId = tenantId, LegalEntityId = legalId,
            Code = "2026-02", NameEn = "Feb", NameAr = "فبراير", FiscalYear = 2026, PeriodNumber = 2,
            StartDate = new DateOnly(2026, 2, 1), EndDate = new DateOnly(2026, 2, 28), Status = AccountingPeriodStatus.Open,
        });
        journals.GetPostedAccountBalancesBeforeDateAsync(tenantId, legalId, new DateOnly(2026, 2, 1), cashId, branchId, null, Arg.Any<CancellationToken>())
            .Returns([new AccountMovementTotals(cashId, 100_000m, 0m)]);
        var j2 = Guid.NewGuid();
        var j2Rev = Guid.NewGuid();
        journals.GetPostedLedgerLinesAsync(tenantId, legalId, cashId, new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28), branchId, null, Arg.Any<CancellationToken>())
            .Returns([
                new PostedJournalLineReadModel(j2, Guid.NewGuid(), periodId, "2026-02", cashId, "JE-2", new DateOnly(2026, 2, 5), DateTime.UtcNow, DateTime.UtcNow, "Operating Expense", null, "EGP", null, null, null, JournalEntryStatus.Reversed, 2, branchId, null, 0m, 10_000m),
                new PostedJournalLineReadModel(j2Rev, Guid.NewGuid(), periodId, "2026-02", cashId, "JE-2-REV", new DateOnly(2026, 2, 6), DateTime.UtcNow, DateTime.UtcNow, "Reversal of JE-2", null, "EGP", null, null, null, JournalEntryStatus.Posted, 2, branchId, null, 10_000m, 0m),
            ]);

        var res = await handler.Handle(new GetGeneralLedgerQuery("le", "cash", "p1", BranchId: "br"), CancellationToken.None);
        Assert.True(res.IsSuccess);
        Assert.Equal(100_000m, res.Value.OpeningBalance);
        Assert.Equal(10_000m, res.Value.PeriodDebitTotal);
        Assert.Equal(10_000m, res.Value.PeriodCreditTotal);
        Assert.Equal(100_000m, res.Value.ClosingBalance);
        Assert.Equal(2, res.Value.Items.Count);
        Assert.Equal(90_000m, res.Value.Items[0].RunningBalance);
        Assert.Equal(100_000m, res.Value.Items[1].RunningBalance);
    }

    [Fact]
    public async Task RejectsDraftEntryOnLedgerDrillDownAndInvalidDateRanges()
    {
        var handler = CreateHandler();
        accounts.GetByIdAsync(capId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = capId, TenantId = tenantId, LegalEntityId = legalId,
            Code = "3010", NameEn = "Capital", NameAr = "رأس المال", AccountType = 3, NormalBalance = 2, IsActive = true, IsPostable = true,
        });

        var invalidRange = await handler.Handle(
            new GetGeneralLedgerQuery("le", "cap", FromDate: new DateOnly(2026, 2, 10), ToDate: new DateOnly(2026, 2, 1)),
            CancellationToken.None
        );
        Assert.True(invalidRange.IsFailure);

        var draftId = Guid.NewGuid();
        ids.TryDecrypt("draft-je").Returns(draftId);
        journals.GetByIdAsync(draftId, Arg.Any<CancellationToken>()).Returns(new JournalEntry
        {
            Id = draftId, TenantId = tenantId, LegalEntityId = legalId, Status = JournalEntryStatus.Draft,
        });

        var detailHandler = new GetGeneralLedgerEntryDetailQueryHandler(
            journals,
            periods,
            accounts,
            user,
            localizer,
            new FinanceOperationalScopeGuard(user, scope),
            ids,
            new SecureIdMapper(Substitute.For<ISecureIdCodec>())
        );
        var draftDrilldown = await detailHandler.Handle(new GetGeneralLedgerEntryDetailQuery("le", "draft-je"), CancellationToken.None);
        Assert.True(draftDrilldown.IsFailure);
    }
}
