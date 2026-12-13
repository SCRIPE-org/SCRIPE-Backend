using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using NSubstitute;

namespace Finance.Application.Tests.Commands;

public sealed class PostAndReverseJournalEntryCommandHandlerTests
{
    private readonly Guid tenantId = Guid.NewGuid();
    private readonly Guid legalId = Guid.NewGuid();
    private readonly Guid periodId = Guid.NewGuid();
    private readonly Guid cashId = Guid.NewGuid();
    private readonly Guid expenseId = Guid.NewGuid();
    private readonly Guid userId = Guid.NewGuid();
    private readonly Guid branchId = Guid.NewGuid();
    private readonly Guid deptId = Guid.NewGuid();

    private readonly IJournalEntryRepository journals = Substitute.For<IJournalEntryRepository>();
    private readonly IAccountingPeriodRepository periods = Substitute.For<IAccountingPeriodRepository>();
    private readonly IAccountingAccountRepository accounts = Substitute.For<IAccountingAccountRepository>();
    private readonly IIdEncryptionService ids = Substitute.For<IIdEncryptionService>();
    private readonly IFinanceUnitOfWork unitOfWork = Substitute.For<IFinanceUnitOfWork>();
    private readonly ILocalizer localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser user = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver scope = Substitute.For<IOperationalScopeAccessResolver>();

    private FinanceOperationalScopeGuard Guard() => new(user, scope);

    private JournalEntry SetupEntry(JournalEntryStatus status)
    {
        user.EffectiveTenantId.Returns(tenantId);
        user.Id.Returns(userId);
        user.HasPermission("finance.journals.approve").Returns(true);
        user.HasPermission("finance.journals.post").Returns(true);
        user.HasPermission("finance.journals.reverse").Returns(true);
        scope.HasTenantWideScopeAsync(tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);

        var entryId = Guid.NewGuid();
        ids.TryDecrypt("je-id").Returns(entryId);
        ids.Encrypt(Arg.Any<Guid>()).Returns("rev-id");

        var entry = new JournalEntry
        {
            Id = entryId,
            TenantId = tenantId,
            LegalEntityId = legalId,
            AccountingPeriodId = periodId,
            EntryNumber = "JE-100",
            EntryDate = new DateOnly(2026, 1, 15),
            Description = "Operating Expense",
            CurrencyCode = "EGP",
            Status = status,
            TotalDebit = 10_000m,
            TotalCredit = 10_000m,
            Version = 1,
        };
        journals.GetByIdAsync(entryId, Arg.Any<CancellationToken>()).Returns(entry);
        journals.GetLinesAsync(tenantId, entryId, Arg.Any<CancellationToken>()).Returns([
            new JournalEntryLine
            {
                Id = Guid.NewGuid(), TenantId = tenantId, JournalEntryId = entryId, LegalEntityId = legalId,
                AccountingAccountId = expenseId, BranchId = branchId, DepartmentId = deptId, LineNumber = 1, DebitAmount = 10_000m, CreditAmount = 0m,
            },
            new JournalEntryLine
            {
                Id = Guid.NewGuid(), TenantId = tenantId, JournalEntryId = entryId, LegalEntityId = legalId,
                AccountingAccountId = cashId, BranchId = branchId, DepartmentId = deptId, LineNumber = 2, DebitAmount = 0m, CreditAmount = 10_000m,
            },
        ]);

        periods.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(new AccountingPeriod
        {
            Id = periodId, TenantId = tenantId, LegalEntityId = legalId, Code = "2026-01",
            NameEn = "Jan", NameAr = "يناير", FiscalYear = 2026, PeriodNumber = 1,
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 1, 31), Status = AccountingPeriodStatus.Open,
        });

        accounts.GetByIdsAsync(tenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([
            new AccountingAccount { Id = expenseId, TenantId = tenantId, LegalEntityId = legalId, Code = "5010", NameEn = "Expense", NameAr = "مصروف", IsActive = true, IsPostable = true },
            new AccountingAccount { Id = cashId, TenantId = tenantId, LegalEntityId = legalId, Code = "1010", NameEn = "Cash", NameAr = "نقدية", IsActive = true, IsPostable = true },
        ]);

        return entry;
    }

    [Fact]
    public async Task ApproveAndPostTransitionAndPreventSecondPostOrDuplicateSource()
    {
        var entry = SetupEntry(JournalEntryStatus.Draft);
        entry.SourceModule = "Venue";
        entry.SourceReference = "RES-99";
        var handler = new ApproveAndPostJournalEntryCommandHandlers(journals, periods, accounts, ids, unitOfWork, localizer, user, Guard());

        Assert.True((await handler.Handle(new ApproveJournalEntryCommand("je-id", 1), CancellationToken.None)).IsSuccess);
        Assert.Equal(JournalEntryStatus.Approved, entry.Status);
        Assert.Equal(userId, entry.ApprovedBy);

        journals.ExistsPostedBySourceAsync(tenantId, legalId, "Venue", "RES-99", entry.Id, Arg.Any<CancellationToken>()).Returns(true);
        var dupSrc = await handler.Handle(new PostJournalEntryCommand("je-id", entry.Version), CancellationToken.None);
        Assert.False(dupSrc.IsSuccess);
        Assert.Equal(ErrorType.Conflict, dupSrc.Error.Type);

        journals.ExistsPostedBySourceAsync(tenantId, legalId, "Venue", "RES-99", entry.Id, Arg.Any<CancellationToken>()).Returns(false);
        Assert.True((await handler.Handle(new PostJournalEntryCommand("je-id", entry.Version), CancellationToken.None)).IsSuccess);
        Assert.Equal(JournalEntryStatus.Posted, entry.Status);
        Assert.Equal(userId, entry.PostedBy);

        var secondPost = await handler.Handle(new PostJournalEntryCommand("je-id"), CancellationToken.None);
        Assert.False(secondPost.IsSuccess);
        Assert.Equal(ErrorType.Conflict, secondPost.Error.Type);
    }

    [Fact]
    public async Task ReverseCreatesOppositePostedEntryAndRejectsDuplicateReversal()
    {
        var original = SetupEntry(JournalEntryStatus.Posted);
        JournalEntry? reversal = null;
        IReadOnlyList<JournalEntryLine>? revLines = null;
        journals.AddAsync(Arg.Do<JournalEntry>(e => reversal = e), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<JournalEntry>()));
        journals.AddLinesAsync(Arg.Do<IEnumerable<JournalEntryLine>>(l => revLines = l.ToList()), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var handler = new ReverseJournalEntryCommandHandler(journals, periods, accounts, ids, unitOfWork, localizer, user, Guard());

        var emptyReason = await handler.Handle(new ReverseJournalEntryCommand("je-id", "  "), CancellationToken.None);
        Assert.False(emptyReason.IsSuccess);
        Assert.Equal(ErrorType.Validation, emptyReason.Error.Type);

        var revRes = await handler.Handle(new ReverseJournalEntryCommand("je-id", "Wrong expense period", null, null, 1), CancellationToken.None);
        Assert.True(revRes.IsSuccess);
        Assert.NotNull(reversal);
        Assert.NotNull(revLines);
        Assert.Equal(JournalEntryStatus.Reversed, original.Status);
        Assert.Equal(reversal.Id, original.ReversedByEntryId);
        Assert.Equal(original.Id, reversal.ReversalOfEntryId);
        Assert.Equal(JournalEntryStatus.Posted, reversal.Status);
        Assert.Equal("JE-100-REV", reversal.EntryNumber);
        Assert.Equal("Wrong expense period", reversal.ReversalReason);
        Assert.Equal(0m, revLines[0].DebitAmount);
        Assert.Equal(10_000m, revLines[0].CreditAmount);
        Assert.Equal(10_000m, revLines[1].DebitAmount);
        Assert.Equal(branchId, revLines[0].BranchId);
        Assert.Equal(deptId, revLines[0].DepartmentId);

        var doubleRev = await handler.Handle(new ReverseJournalEntryCommand("je-id", "Second attempt"), CancellationToken.None);
        Assert.False(doubleRev.IsSuccess);
        Assert.Equal(ErrorType.Conflict, doubleRev.Error.Type);
    }
}
