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

public sealed class ExpenseCategoryCommandHandlerTests
{
    [Fact]
    public async Task RejectsNonExpenseOrInactiveAccount_AndPreventsCircularParent()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var assetAccId = Guid.NewGuid();
        var expAccId = Guid.NewGuid();
        var catAId = Guid.NewGuid();
        var catBId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenant);
        user.EffectiveTenantId.Returns(tenant);
        user.IsAuthenticated.Returns(true);
        user.HasPermission("finance.expense-categories.manage").Returns(true);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var scopeGuard = new FinanceOperationalScopeGuard(user, scopeResolver);

        var legalReader = Substitute.For<ILegalEntityReader>();
        legalReader.GetByIdAsync(tenant, legal, Arg.Any<CancellationToken>())
            .Returns(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legal, tenant, "Co", true)));

        var accounts = Substitute.For<IAccountingAccountRepository>();
        accounts.GetByIdAsync(assetAccId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = assetAccId, TenantId = tenant, LegalEntityId = legal, Code = "1010", NameEn = "Cash", NameAr = "نقدية",
            AccountType = (int)AccountingAccountType.Asset, IsActive = true, IsPostable = true,
        });
        accounts.GetByIdAsync(expAccId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = expAccId, TenantId = tenant, LegalEntityId = legal, Code = "5010", NameEn = "Office", NameAr = "مكتب",
            AccountType = (int)AccountingAccountType.Expense, IsActive = true, IsPostable = true,
        });

        var catA = new ExpenseCategory { Id = catAId, TenantId = tenant, LegalEntityId = legal, Code = "CAT-A", NameEn = "A", NameAr = "أ", DefaultExpenseAccountId = expAccId, IsActive = true };
        var catB = new ExpenseCategory { Id = catBId, TenantId = tenant, LegalEntityId = legal, Code = "CAT-B", NameEn = "B", NameAr = "ب", ParentCategoryId = catAId, DefaultExpenseAccountId = expAccId, IsActive = true };

        var categories = Substitute.For<IExpenseCategoryRepository>();
        categories.GetByIdAsync(catAId, Arg.Any<CancellationToken>()).Returns(catA);
        categories.GetByIdAsync(catBId, Arg.Any<CancellationToken>()).Returns(catB);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("le").Returns(legal);
        ids.TryDecrypt("asset").Returns(assetAccId);
        ids.TryDecrypt("exp").Returns(expAccId);
        ids.TryDecrypt("catA").Returns(catAId);
        ids.TryDecrypt("catB").Returns(catBId);

        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => c.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(c => c.ArgAt<string>(0));

        var uow = Substitute.For<IFinanceUnitOfWork>();

        var createHandler = new CreateExpenseCategoryCommandHandler(categories, accounts, ids, uow, l, user, legalReader, scopeGuard);
        var assetRes = await createHandler.Handle(new CreateExpenseCategoryCommand("le", "OFF", "Office", "مكتب", null, null, "asset"), CancellationToken.None);
        Assert.False(assetRes.IsSuccess);
        Assert.Equal(ErrorCodes.InvalidFormat, assetRes.Error.Code);

        var updateHandler = new UpdateExpenseCategoryCommandHandler(categories, accounts, ids, uow, l, user, legalReader, scopeGuard);
        var cycleRes = await updateHandler.Handle(new UpdateExpenseCategoryCommand("catA", "CAT-A", "A", "أ", null, "catB", "exp", true, 1), CancellationToken.None);
        Assert.False(cycleRes.IsSuccess);
        Assert.Equal(ErrorCodes.InvalidFormat, cycleRes.Error.Code);
    }
}
