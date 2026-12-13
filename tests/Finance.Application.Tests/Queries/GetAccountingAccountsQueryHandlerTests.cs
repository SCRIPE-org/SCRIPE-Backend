using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Queries;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using NSubstitute;

namespace Finance.Application.Tests.Queries;

public sealed class GetAccountingAccountsQueryHandlerTests
{
    [Fact]
    public async Task ListFiltersRepositoryByTenantAndLegalEntityAndClampsPageSize()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        var repository = Substitute.For<IAccountingAccountRepository>();
        var legalReader = Substitute.For<ILegalEntityReader>();
        var ids = Substitute.For<IIdEncryptionService>();
        user.EffectiveTenantId.Returns(tenant);
        user.HasPermission("finance.accounts.view").Returns(true);
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        ids.TryDecrypt("legal").Returns(legal);
        legalReader.GetByIdAsync(tenant, legal, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legal, tenant, "Company", true))));
        repository.GetPagedAsync(tenant, legal, 1, 100, "cash", null, null, null, null, false, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(((IReadOnlyList<AccountingAccount>)Array.Empty<AccountingAccount>(), 0)));

        var handler = new GetAccountingAccountsQueryHandler(repository, Substitute.For<IMapper>(), user, legalReader,
            Substitute.For<ILocalizer>(), new FinanceOperationalScopeGuard(user, scope), ids);
        var result = await handler.Handle(new GetAccountingAccountsQuery("legal", 0, 1000, "cash"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await repository.Received(1).GetPagedAsync(tenant, legal, 1, 100, "cash", null, null, null, null, false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListWithoutTenantWideScopeDoesNotReadAccounts()
    {
        var tenant = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        var repository = Substitute.For<IAccountingAccountRepository>();
        user.EffectiveTenantId.Returns(tenant);
        user.HasPermission("finance.accounts.view").Returns(true);
        var handler = new GetAccountingAccountsQueryHandler(repository, Substitute.For<IMapper>(), user,
            Substitute.For<ILegalEntityReader>(), Substitute.For<ILocalizer>(), new FinanceOperationalScopeGuard(user, scope),
            Substitute.For<IIdEncryptionService>());

        var result = await handler.Handle(new GetAccountingAccountsQuery("legal"), CancellationToken.None);

        Assert.True(result.IsFailure);
        await repository.DidNotReceiveWithAnyArgs().GetPagedAsync(default, default, default, default, default, default, default, default, default, default, default);
    }

    [Fact]
    public async Task ListWithoutViewPermissionDoesNotReadLegalEntityOrAccounts()
    {
        var user = Substitute.For<ICurrentUser>();
        user.EffectiveTenantId.Returns(Guid.NewGuid());
        var repository = Substitute.For<IAccountingAccountRepository>();
        var legalReader = Substitute.For<ILegalEntityReader>();
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        var handler = new GetAccountingAccountsQueryHandler(repository, Substitute.For<IMapper>(), user,
            legalReader, Substitute.For<ILocalizer>(), new FinanceOperationalScopeGuard(user, scope),
            Substitute.For<IIdEncryptionService>());

        var result = await handler.Handle(new GetAccountingAccountsQuery("legal"), CancellationToken.None);

        Assert.True(result.IsFailure);
        await legalReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await repository.DidNotReceiveWithAnyArgs().GetPagedAsync(default, default, default, default, default, default, default, default, default, default, default);
    }

    [Fact]
    public async Task ListRejectsLegalEntityOutsideTenantWithoutReadingAccounts()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.EffectiveTenantId.Returns(tenant);
        user.HasPermission("finance.accounts.view").Returns(true);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("legal").Returns(legal);
        var legalReader = Substitute.For<ILegalEntityReader>();
        legalReader.GetByIdAsync(tenant, legal, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<LegalEntitySummary>>(Error.NotFound(ErrorCodes.NotFound, "Not found")));
        var repository = Substitute.For<IAccountingAccountRepository>();
        var handler = new GetAccountingAccountsQueryHandler(repository, Substitute.For<IMapper>(), user,
            legalReader, Substitute.For<ILocalizer>(), new FinanceOperationalScopeGuard(user, scope), ids);

        var result = await handler.Handle(new GetAccountingAccountsQuery("legal"), CancellationToken.None);

        Assert.True(result.IsFailure);
        await repository.DidNotReceiveWithAnyArgs().GetPagedAsync(default, default, default, default, default, default, default, default, default, default, default);
    }

    [Fact]
    public async Task ListPassesValidatedHierarchyAndStatusFiltersWithTenantScope()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var parent = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.EffectiveTenantId.Returns(tenant);
        user.HasPermission("finance.accounts.view").Returns(true);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("legal").Returns(legal);
        ids.TryDecrypt("parent").Returns(parent);
        var legalReader = Substitute.For<ILegalEntityReader>();
        legalReader.GetByIdAsync(tenant, legal, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legal, tenant, "Company", true))));
        var repository = Substitute.For<IAccountingAccountRepository>();
        repository.GetPagedAsync(tenant, legal, 1, 20, null, 1, true, false, parent, false, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(((IReadOnlyList<AccountingAccount>)Array.Empty<AccountingAccount>(), 0)));
        var handler = new GetAccountingAccountsQueryHandler(repository, Substitute.For<IMapper>(), user,
            legalReader, Substitute.For<ILocalizer>(), new FinanceOperationalScopeGuard(user, scope), ids);

        var result = await handler.Handle(new GetAccountingAccountsQuery("legal", AccountType: 1, IsActive: true,
            IsPostable: false, ParentAccountId: "parent"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await repository.Received(1).GetPagedAsync(tenant, legal, 1, 20, null, 1, true, false, parent, false, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0, null, false)]
    [InlineData(6, null, false)]
    [InlineData(null, "malformed", false)]
    [InlineData(null, "parent", true)]
    public async Task RejectsInvalidOrContradictoryFilters(int? type, string? parentToken, bool rootsOnly)
    {
        var tenant = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.EffectiveTenantId.Returns(tenant);
        user.HasPermission("finance.accounts.view").Returns(true);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("legal").Returns(Guid.NewGuid());
        ids.TryDecrypt("parent").Returns(Guid.NewGuid());
        var repository = Substitute.For<IAccountingAccountRepository>();
        var handler = new GetAccountingAccountsQueryHandler(repository, Substitute.For<IMapper>(), user,
            Substitute.For<ILegalEntityReader>(), Substitute.For<ILocalizer>(), new FinanceOperationalScopeGuard(user, scope), ids);

        var result = await handler.Handle(new GetAccountingAccountsQuery("legal", AccountType: type,
            ParentAccountId: parentToken, RootsOnly: rootsOnly), CancellationToken.None);

        Assert.True(result.IsFailure);
        await repository.DidNotReceiveWithAnyArgs().GetPagedAsync(default, default, default, default, default, default, default, default, default, default, default);
    }
}
