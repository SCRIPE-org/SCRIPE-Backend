using Core.Application.Abstractions;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Commands;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using NSubstitute;
using Finance.Application.Authorization;

namespace Finance.Application.Tests.Commands;

public sealed class DeleteAccountingAccountCommandHandlerTests
{
    [Fact]
    public async Task DeleteRemainsDisabledUntilJournalReferenceChecksExist()
    {
        var tenant = Guid.NewGuid();
        var id = Guid.NewGuid();
        var repository = Substitute.For<IAccountingAccountRepository>();
        var ids = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IFinanceUnitOfWork>();
        var user = Substitute.For<ICurrentUser>();
        user.EffectiveTenantId.Returns(tenant);
        user.HasPermission("finance.accounts.delete").Returns(true);
        ids.TryDecrypt("id").Returns(id);
        repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(new AccountingAccount { Id = id, TenantId = tenant });
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var handler = new DeleteAccountingAccountCommandHandler(repository, ids, uow, Substitute.For<ILocalizer>(), user, new FinanceOperationalScopeGuard(user, scope));

        var result = await handler.Handle(new DeleteAccountingAccountCommand("id"), CancellationToken.None);
        Assert.True(result.IsFailure);
        repository.DidNotReceiveWithAnyArgs().Delete(default!);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }
}
