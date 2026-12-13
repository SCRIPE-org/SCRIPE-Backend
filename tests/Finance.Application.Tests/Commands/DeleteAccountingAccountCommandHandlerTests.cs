using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using NSubstitute;

namespace Finance.Application.Tests.Commands;

public sealed class DeleteAccountingAccountCommandHandlerTests
{
    [Fact]
    public async Task BlocksDeletionWhenAccountHasPostedTransactionsOrChildren()
    {
        var tenant = Guid.NewGuid();
        var id = Guid.NewGuid();
        var repository = Substitute.For<IAccountingAccountRepository>();
        var journals = Substitute.For<IJournalEntryRepository>();
        var ids = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IFinanceUnitOfWork>();
        var user = Substitute.For<ICurrentUser>();
        user.EffectiveTenantId.Returns(tenant);
        user.HasPermission("finance.accounts.delete").Returns(true);
        ids.TryDecrypt("id").Returns(id);
        repository.GetByIdAsync(id, Arg.Any<CancellationToken>())
            .Returns(new AccountingAccount { Id = id, TenantId = tenant, LegalEntityId = Guid.NewGuid() });
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var handler = new DeleteAccountingAccountCommandHandler(
            repository,
            journals,
            ids,
            uow,
            Substitute.For<ILocalizer>(),
            user,
            new FinanceOperationalScopeGuard(user, scope)
        );

        journals.HasPostedLinesForAccountAsync(tenant, id, Arg.Any<CancellationToken>()).Returns(true);
        var postedResult = await handler.Handle(new DeleteAccountingAccountCommand("id"), CancellationToken.None);
        Assert.False(postedResult.IsSuccess);
        Assert.Equal(ErrorType.Conflict, postedResult.Error.Type);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);

        journals.HasPostedLinesForAccountAsync(tenant, id, Arg.Any<CancellationToken>()).Returns(false);
        repository.HasChildrenAsync(tenant, id, Arg.Any<CancellationToken>()).Returns(true);
        var childResult = await handler.Handle(new DeleteAccountingAccountCommand("id"), CancellationToken.None);
        Assert.False(childResult.IsSuccess);
        Assert.Equal(ErrorType.Conflict, childResult.Error.Type);
    }

    [Fact]
    public async Task SoftDeletesUnusedAccountCleanly()
    {
        var tenant = Guid.NewGuid();
        var id = Guid.NewGuid();
        var repository = Substitute.For<IAccountingAccountRepository>();
        var journals = Substitute.For<IJournalEntryRepository>();
        var ids = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IFinanceUnitOfWork>();
        var user = Substitute.For<ICurrentUser>();
        var account = new AccountingAccount { Id = id, TenantId = tenant, LegalEntityId = Guid.NewGuid(), IsActive = true };
        user.EffectiveTenantId.Returns(tenant);
        user.HasPermission("finance.accounts.delete").Returns(true);
        ids.TryDecrypt("id").Returns(id);
        repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(account);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var handler = new DeleteAccountingAccountCommandHandler(
            repository,
            journals,
            ids,
            uow,
            Substitute.For<ILocalizer>(),
            user,
            new FinanceOperationalScopeGuard(user, scope)
        );

        var result = await handler.Handle(new DeleteAccountingAccountCommand("id"), CancellationToken.None);
        Assert.True(result.IsSuccess);
        Assert.True(account.IsDeleted);
        Assert.False(account.IsActive);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
