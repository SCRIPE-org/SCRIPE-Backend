using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Finance.Application.Tests.Commands;

public sealed class AccountingPeriodCommandHandlerTests
{
    private readonly Guid tenantId = Guid.NewGuid();
    private readonly Guid legalId = Guid.NewGuid();
    private readonly Guid userId = Guid.NewGuid();
    private readonly IAccountingPeriodRepository repository = Substitute.For<IAccountingPeriodRepository>();
    private readonly IJournalEntryRepository journals = Substitute.For<IJournalEntryRepository>();
    private readonly IIdEncryptionService ids = Substitute.For<IIdEncryptionService>();
    private readonly IFinanceUnitOfWork unitOfWork = Substitute.For<IFinanceUnitOfWork>();
    private readonly ILocalizer localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser user = Substitute.For<ICurrentUser>();
    private readonly ILegalEntityReader legalEntities = Substitute.For<ILegalEntityReader>();
    private readonly IOperationalScopeAccessResolver scope = Substitute.For<IOperationalScopeAccessResolver>();

    private FinanceOperationalScopeGuard Guard() => new(user, scope);

    private void SetupUser(params string[] permissions)
    {
        user.EffectiveTenantId.Returns(tenantId);
        user.Id.Returns(userId);
        foreach (var permission in permissions)
            user.HasPermission(permission).Returns(true);
        scope.HasTenantWideScopeAsync(tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        legalEntities.GetByIdAsync(tenantId, legalId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legalId, tenantId, "Company", true))));
        ids.Encrypt(Arg.Any<Guid>()).Returns("enc-period");
        ids.TryDecrypt("legal-id").Returns(legalId);
    }

    [Fact]
    public async Task CreatePersistsValidPeriodAndNormalizesCode()
    {
        SetupUser("finance.periods.create");
        AccountingPeriod? added = null;
        repository
            .AddAsync(Arg.Do<AccountingPeriod>(p => added = p), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<AccountingPeriod>()));
        var handler = new CreateAccountingPeriodCommandHandler(repository, ids, unitOfWork, localizer, user, legalEntities, Guard());

        var result = await handler.Handle(
            new CreateAccountingPeriodCommand("legal-id", " 2026-jan ", "January 2026", "يناير 2026", 2026, 1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.NotNull(added);
        Assert.Equal("2026-JAN", added.Code);
        Assert.Equal(AccountingPeriodStatus.Open, added.Status);
        Assert.Equal(tenantId, added.TenantId);
    }

    [Fact]
    public async Task CreateRejectsInvertedDatesAndOverlappingRanges()
    {
        SetupUser("finance.periods.create");
        var handler = new CreateAccountingPeriodCommandHandler(repository, ids, unitOfWork, localizer, user, legalEntities, Guard());

        var invalidRange = await handler.Handle(
            new CreateAccountingPeriodCommand("legal-id", "2026-01", "Jan", "يناير", 2026, 1, new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 31)),
            CancellationToken.None
        );
        Assert.False(invalidRange.IsSuccess);
        Assert.Equal(ErrorType.Validation, invalidRange.Error.Type);

        repository.HasOverlappingDatesAsync(tenantId, legalId, new DateOnly(2026, 1, 15), new DateOnly(2026, 2, 15), null, Arg.Any<CancellationToken>())
            .Returns(true);
        var overlap = await handler.Handle(
            new CreateAccountingPeriodCommand("legal-id", "2026-02", "Feb", "فبراير", 2026, 2, new DateOnly(2026, 1, 15), new DateOnly(2026, 2, 15)),
            CancellationToken.None
        );
        Assert.False(overlap.IsSuccess);
        Assert.Equal(ErrorType.Conflict, overlap.Error.Type);
    }

    [Fact]
    public async Task UpdateBlocksClosedPeriodAndStaleConcurrencyToken()
    {
        SetupUser("finance.periods.update");
        var periodId = Guid.NewGuid();
        ids.TryDecrypt("period-id").Returns(periodId);
        var entity = new AccountingPeriod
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
            Status = AccountingPeriodStatus.Closed,
            Version = 2,
        };
        repository.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(entity);
        var handler = new UpdateAccountingPeriodCommandHandler(repository, ids, unitOfWork, localizer, user, Guard());

        var closedResult = await handler.Handle(
            new UpdateAccountingPeriodCommand("period-id", "2026-01", "Jan 2", "يناير 2", 2026, 1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), 2),
            CancellationToken.None
        );
        Assert.False(closedResult.IsSuccess);
        Assert.Equal(ErrorType.Conflict, closedResult.Error.Type);

        entity.Status = AccountingPeriodStatus.Open;
        var staleResult = await handler.Handle(
            new UpdateAccountingPeriodCommand("period-id", "2026-01", "Jan 2", "يناير 2", 2026, 1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), 1),
            CancellationToken.None
        );
        Assert.False(staleResult.IsSuccess);
        Assert.Equal(ErrorType.Conflict, staleResult.Error.Type);
    }

    [Fact]
    public async Task TransitionsEnforceOpenClosedLockedLifecycleAndPermissions()
    {
        SetupUser("finance.periods.close", "finance.periods.reopen", "finance.periods.lock");
        var periodId = Guid.NewGuid();
        ids.TryDecrypt("period-id").Returns(periodId);
        var entity = new AccountingPeriod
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
            Version = 1,
        };
        repository.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(entity);
        var handler = new TransitionAccountingPeriodCommandHandler(repository, journals, ids, unitOfWork, localizer, user, Guard());

        journals.HasUnpostedEntriesForPeriodAsync(tenantId, periodId, Arg.Any<CancellationToken>()).Returns(true);
        var blockedByDraft = await handler.Handle(new CloseAccountingPeriodCommand("period-id"), CancellationToken.None);
        Assert.False(blockedByDraft.IsSuccess);
        Assert.Equal(ErrorType.Conflict, blockedByDraft.Error.Type);

        journals.HasUnpostedEntriesForPeriodAsync(tenantId, periodId, Arg.Any<CancellationToken>()).Returns(false);
        Assert.True((await handler.Handle(new CloseAccountingPeriodCommand("period-id"), CancellationToken.None)).IsSuccess);
        Assert.Equal(AccountingPeriodStatus.Closed, entity.Status);
        Assert.NotNull(entity.ClosedAt);

        Assert.True((await handler.Handle(new ReopenAccountingPeriodCommand("period-id"), CancellationToken.None)).IsSuccess);
        Assert.Equal(AccountingPeriodStatus.Open, entity.Status);
        Assert.Null(entity.ClosedAt);

        Assert.True((await handler.Handle(new LockAccountingPeriodCommand("period-id"), CancellationToken.None)).IsSuccess);
        Assert.Equal(AccountingPeriodStatus.Locked, entity.Status);

        var reopenLocked = await handler.Handle(new ReopenAccountingPeriodCommand("period-id"), CancellationToken.None);
        Assert.False(reopenLocked.IsSuccess);
        Assert.Equal(ErrorType.Conflict, reopenLocked.Error.Type);
    }

    [Fact]
    public async Task RejectsCrossTenantReadOrTransition()
    {
        SetupUser("finance.periods.close");
        var periodId = Guid.NewGuid();
        ids.TryDecrypt("period-id").Returns(periodId);
        repository.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(new AccountingPeriod
        {
            Id = periodId,
            TenantId = Guid.NewGuid(),
            LegalEntityId = legalId,
            Code = "2026-01",
            NameEn = "Jan",
            NameAr = "يناير",
            FiscalYear = 2026,
            PeriodNumber = 1,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 1, 31),
        });
        var handler = new TransitionAccountingPeriodCommandHandler(repository, journals, ids, unitOfWork, localizer, user, Guard());

        var result = await handler.Handle(new CloseAccountingPeriodCommand("period-id"), CancellationToken.None);
        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }
}
