using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Commands;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using NSubstitute;
using Finance.Application.Authorization;

namespace Finance.Application.Tests.Commands;

public sealed class UpdateAccountingAccountCommandHandlerTests
{
    private readonly Guid tenant = Guid.NewGuid();
    private readonly Guid legal = Guid.NewGuid();
    private readonly Guid accountId = Guid.NewGuid();
    private readonly IAccountingAccountRepository repository = Substitute.For<IAccountingAccountRepository>();
    private readonly IIdEncryptionService ids = Substitute.For<IIdEncryptionService>();
    private readonly IFinanceUnitOfWork uow = Substitute.For<IFinanceUnitOfWork>();
    private readonly ILocalizer localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser user = Substitute.For<ICurrentUser>();
    private readonly ILegalEntityReader legalEntities = Substitute.For<ILegalEntityReader>();
    private readonly IOperationalScopeAccessResolver scope = Substitute.For<IOperationalScopeAccessResolver>();

    private UpdateAccountingAccountCommandHandler Handler() => new(repository, ids, uow, localizer, user, legalEntities, new FinanceOperationalScopeGuard(user, scope));
    private UpdateAccountingAccountCommand Command(Guid? parent = null) => new("account", "1000", "Cash", "نقدية", "legal-id", parent?.ToString(), 1, 1, true, true, 1);

    private void Configure(AccountingAccount account)
    {
        user.EffectiveTenantId.Returns(tenant);
        user.HasPermission("finance.accounts.update").Returns(true);
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        ids.TryDecrypt("account").Returns(accountId);
        ids.TryDecrypt("legal-id").Returns(legal);
        ids.TryDecrypt(accountId.ToString()).Returns(accountId);
        repository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        legalEntities.GetByIdAsync(tenant, legal, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legal, tenant, "Company", true))));
    }

    [Fact]
    public async Task UpdatesAccountForOwningTenant()
    {
        var account = new AccountingAccount { Id = accountId, TenantId = tenant, LegalEntityId = legal, IsActive = true };
        Configure(account);
        var result = await Handler().Handle(Command(), CancellationToken.None);
        Assert.True(result.IsSuccess);
        Assert.Equal("1000", account.Code);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RejectsAccountFromAnotherTenant()
    {
        Configure(new AccountingAccount { Id = accountId, TenantId = Guid.NewGuid(), LegalEntityId = legal });
        var result = await Handler().Handle(Command(), CancellationToken.None);
        Assert.True(result.IsFailure);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task RejectsSelfParentCycle()
    {
        Configure(new AccountingAccount { Id = accountId, TenantId = tenant, LegalEntityId = legal, IsActive = true });
        var result = await Handler().Handle(Command(accountId), CancellationToken.None);
        Assert.True(result.IsFailure);
        repository.Received(1).DiscardTreeGuard(tenant, legal);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task RejectsIndirectParentCycle()
    {
        Configure(new AccountingAccount { Id = accountId, TenantId = tenant, LegalEntityId = legal, IsActive = true });
        var parentId = Guid.NewGuid();
        ids.TryDecrypt(parentId.ToString()).Returns(parentId);
        repository.GetByIdAsync(parentId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = parentId, TenantId = tenant, LegalEntityId = legal, AccountType = 1,
            ParentAccountId = accountId, IsActive = true, IsPostable = false,
        });
        var result = await Handler().Handle(Command(parentId), CancellationToken.None);
        Assert.True(result.IsFailure);
        repository.Received(1).DiscardTreeGuard(tenant, legal);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task RejectsStaleVersion()
    {
        Configure(new AccountingAccount { Id = accountId, TenantId = tenant, LegalEntityId = legal, IsActive = true, Version = 2 });
        var result = await Handler().Handle(Command(), CancellationToken.None);
        Assert.True(result.IsFailure);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task BlocksDeactivatingParentWithActiveChildrenButAllowsWhenAllChildrenInactive()
    {
        var parent = new AccountingAccount { Id = accountId, TenantId = tenant, LegalEntityId = legal, AccountType = 1, IsPostable = false, IsActive = true, Version = 1 };
        Configure(parent);
        repository.HasActiveChildrenAsync(tenant, accountId, Arg.Any<CancellationToken>()).Returns(true);

        var blocked = await Handler().Handle(Command() with { IsPostable = false, IsActive = false }, CancellationToken.None);
        Assert.True(blocked.IsFailure);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);

        repository.HasActiveChildrenAsync(tenant, accountId, Arg.Any<CancellationToken>()).Returns(false);
        repository.HasChildrenAsync(tenant, accountId, Arg.Any<CancellationToken>()).Returns(true);
        var allowed = await Handler().Handle(Command() with { IsPostable = false, IsActive = false }, CancellationToken.None);
        Assert.True(allowed.IsSuccess);
        Assert.False(parent.IsActive);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
