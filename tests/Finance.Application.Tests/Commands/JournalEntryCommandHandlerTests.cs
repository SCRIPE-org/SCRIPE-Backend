using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using NSubstitute;

namespace Finance.Application.Tests.Commands;

public sealed class JournalEntryCommandHandlerTests
{
    private readonly Guid tenantId = Guid.NewGuid();
    private readonly Guid legalId = Guid.NewGuid();
    private readonly Guid periodId = Guid.NewGuid();
    private readonly Guid cashId = Guid.NewGuid();
    private readonly Guid revId = Guid.NewGuid();
    private readonly IJournalEntryRepository journals = Substitute.For<IJournalEntryRepository>();
    private readonly IAccountingPeriodRepository periods = Substitute.For<IAccountingPeriodRepository>();
    private readonly IAccountingAccountRepository accounts = Substitute.For<IAccountingAccountRepository>();
    private readonly IIdEncryptionService ids = Substitute.For<IIdEncryptionService>();
    private readonly IFinanceUnitOfWork unitOfWork = Substitute.For<IFinanceUnitOfWork>();
    private readonly ILocalizer localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser user = Substitute.For<ICurrentUser>();
    private readonly ILegalEntityReader legalEntities = Substitute.For<ILegalEntityReader>();
    private readonly IOperationalScopeAccessResolver scope = Substitute.For<IOperationalScopeAccessResolver>();

    private FinanceOperationalScopeGuard Guard() => new(user, scope);

    private void SetupDefaults(params string[] permissions)
    {
        user.EffectiveTenantId.Returns(tenantId);
        foreach (var p in permissions)
            user.HasPermission(p).Returns(true);
        scope.HasTenantWideScopeAsync(tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        legalEntities.GetByIdAsync(tenantId, legalId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legalId, tenantId, "Company", true))));

        ids.TryDecrypt("legal-id").Returns(legalId);
        ids.TryDecrypt("period-id").Returns(periodId);
        ids.TryDecrypt("acc-cash").Returns(cashId);
        ids.TryDecrypt("acc-rev").Returns(revId);
        ids.Encrypt(Arg.Any<Guid>()).Returns("enc-je");

        periods.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(new AccountingPeriod
        {
            Id = periodId,
            TenantId = tenantId,
            LegalEntityId = legalId,
            Code = "2026-01",
            NameEn = "Jan",
            NameAr = "يناير",
            FiscalYear = 2026,
            PeriodNumber = 1,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 1, 31),
            Status = AccountingPeriodStatus.Open,
        });

        accounts.GetByIdAsync(cashId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = cashId, TenantId = tenantId, LegalEntityId = legalId, Code = "1010", NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = true,
        });
        accounts.GetByIdAsync(revId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = revId, TenantId = tenantId, LegalEntityId = legalId, Code = "4010", NameEn = "Revenue", NameAr = "إيراد", AccountType = 4, NormalBalance = 2, IsActive = true, IsPostable = true,
        });
    }

    [Fact]
    public async Task CreatePersistsBalancedDraftAndNormalizesNumber()
    {
        SetupDefaults("finance.journals.create");
        JournalEntry? added = null;
        journals.AddAsync(Arg.Do<JournalEntry>(e => added = e), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<JournalEntry>()));

        var handler = new CreateJournalEntryCommandHandler(journals, periods, accounts, ids, unitOfWork, localizer, user, legalEntities, Guard());
        var result = await handler.Handle(
            new CreateJournalEntryCommand(
                "legal-id",
                "period-id",
                " je-2026-001 ",
                new DateOnly(2026, 1, 15),
                "Cash receipt",
                "egp",
                "REF-1",
                [
                    new JournalEntryLineRequest("acc-cash", "Cash in", 1500.50m, 0m),
                    new JournalEntryLineRequest("acc-rev", "Service fee", 0m, 1500.50m),
                ]
            ),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.NotNull(added);
        Assert.Equal("JE-2026-001", added.EntryNumber);
        Assert.Equal("EGP", added.CurrencyCode);
        Assert.Equal(JournalEntryStatus.Draft, added.Status);
        Assert.Equal(1500.50m, added.TotalDebit);
        Assert.Equal(1500.50m, added.TotalCredit);
    }

    [Fact]
    public async Task CreateRejectsUnbalancedClosedPeriodOutsideDateAndGroupingAccount()
    {
        SetupDefaults("finance.journals.create");
        var handler = new CreateJournalEntryCommandHandler(journals, periods, accounts, ids, unitOfWork, localizer, user, legalEntities, Guard());

        // Unbalanced
        var unbalanced = await handler.Handle(
            new CreateJournalEntryCommand("legal-id", "period-id", "JE-1", new DateOnly(2026, 1, 15), "Desc", "EGP", null,
                [new JournalEntryLineRequest("acc-cash", null, 100m, 0m), new JournalEntryLineRequest("acc-rev", null, 0m, 99m)]),
            CancellationToken.None);
        Assert.False(unbalanced.IsSuccess);
        Assert.Equal(ErrorType.Validation, unbalanced.Error.Type);

        // Date outside period
        var outsideDate = await handler.Handle(
            new CreateJournalEntryCommand("legal-id", "period-id", "JE-1", new DateOnly(2026, 2, 1), "Desc", "EGP", null,
                [new JournalEntryLineRequest("acc-cash", null, 100m, 0m), new JournalEntryLineRequest("acc-rev", null, 0m, 100m)]),
            CancellationToken.None);
        Assert.False(outsideDate.IsSuccess);
        Assert.Equal(ErrorType.Validation, outsideDate.Error.Type);

        // Non-postable account
        var groupingId = Guid.NewGuid();
        ids.TryDecrypt("acc-group").Returns(groupingId);
        accounts.GetByIdAsync(groupingId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = groupingId, TenantId = tenantId, LegalEntityId = legalId, Code = "1000", NameEn = "Assets", NameAr = "أصول", AccountType = 1, NormalBalance = 1, IsActive = true, IsPostable = false,
        });
        var groupingRes = await handler.Handle(
            new CreateJournalEntryCommand("legal-id", "period-id", "JE-1", new DateOnly(2026, 1, 15), "Desc", "EGP", null,
                [new JournalEntryLineRequest("acc-group", null, 100m, 0m), new JournalEntryLineRequest("acc-rev", null, 0m, 100m)]),
            CancellationToken.None);
        Assert.False(groupingRes.IsSuccess);
        Assert.Equal(ErrorType.Validation, groupingRes.Error.Type);

        // Closed period
        periods.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(new AccountingPeriod
        {
            Id = periodId, TenantId = tenantId, LegalEntityId = legalId, Code = "2026-01", NameEn = "Jan", NameAr = "يناير", FiscalYear = 2026, PeriodNumber = 1,
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 1, 31), Status = AccountingPeriodStatus.Closed,
        });
        var closedRes = await handler.Handle(
            new CreateJournalEntryCommand("legal-id", "period-id", "JE-1", new DateOnly(2026, 1, 15), "Desc", "EGP", null,
                [new JournalEntryLineRequest("acc-cash", null, 100m, 0m), new JournalEntryLineRequest("acc-rev", null, 0m, 100m)]),
            CancellationToken.None);
        Assert.False(closedRes.IsSuccess);
        Assert.Equal(ErrorType.Conflict, closedRes.Error.Type);
    }

    [Fact]
    public async Task UpdateAndDeleteBlockNonDraftJournalEntries()
    {
        SetupDefaults("finance.journals.update", "finance.journals.delete");
        var jeId = Guid.NewGuid();
        ids.TryDecrypt("je-id").Returns(jeId);
        journals.GetByIdAsync(jeId, Arg.Any<CancellationToken>()).Returns(new JournalEntry
        {
            Id = jeId, TenantId = tenantId, LegalEntityId = legalId, AccountingPeriodId = periodId, EntryNumber = "JE-1", EntryDate = new DateOnly(2026, 1, 10), Description = "Posted", CurrencyCode = "EGP", Status = JournalEntryStatus.Posted, Version = 2,
        });

        var updateHandler = new UpdateJournalEntryCommandHandler(journals, periods, accounts, ids, unitOfWork, localizer, user, Guard());
        var updRes = await updateHandler.Handle(
            new UpdateJournalEntryCommand("je-id", "period-id", "JE-1", new DateOnly(2026, 1, 10), "New", "EGP", null,
                [new JournalEntryLineRequest("acc-cash", null, 10m, 0m), new JournalEntryLineRequest("acc-rev", null, 0m, 10m)], 2),
            CancellationToken.None);
        Assert.False(updRes.IsSuccess);
        Assert.Equal(ErrorType.Conflict, updRes.Error.Type);

        var delHandler = new DeleteJournalEntryCommandHandler(journals, ids, unitOfWork, localizer, user, Guard());
        var delRes = await delHandler.Handle(new DeleteJournalEntryCommand("je-id", 2), CancellationToken.None);
        Assert.False(delRes.IsSuccess);
        Assert.Equal(ErrorType.Conflict, delRes.Error.Type);
    }
}
