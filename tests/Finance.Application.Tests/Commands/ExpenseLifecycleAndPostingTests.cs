using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Expenses;
using Finance.Domain.Interfaces;
using NSubstitute;

namespace Finance.Application.Tests.Commands;

public sealed class ExpenseLifecycleAndPostingTests
{
    [Fact]
    public async Task RejectsUnauthorizedApproval_AndDuplicatePosting_AndStaleRowVersion()
    {
        var tenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var expId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var expAccId = Guid.NewGuid();
        var cashAccId = Guid.NewGuid();

        var expenses = Substitute.For<IExpenseRepository>();
        var journals = Substitute.For<IJournalEntryRepository>();
        var periods = Substitute.For<IAccountingPeriodRepository>();
        var accounts = Substitute.For<IAccountingAccountRepository>();
        var ids = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IFinanceUnitOfWork>();
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => c.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(c => c.ArgAt<string>(0));

        ids.TryDecrypt("exp").Returns(expId);
        ids.TryDecrypt("p1").Returns(periodId);
        ids.TryDecrypt("cash").Returns(cashAccId);
        ids.Encrypt(Arg.Any<Guid>()).Returns(c => c.ArgAt<Guid>(0).ToString("N"));

        var expense = new Expense
        {
            Id = expId,
            TenantId = tenant,
            LegalEntityId = legal,
            ExpenseNumber = "EXP-2026-00001",
            ExpenseDate = new DateOnly(2026, 3, 15),
            Description = "Office paper",
            CategoryId = Guid.NewGuid(),
            CurrencyCode = "EGP",
            SubtotalAmount = 5000m,
            TaxAmount = 0m,
            TotalAmount = 5000m,
            Status = ExpenseStatus.Submitted,
            PaymentMode = ExpensePaymentMode.PaidImmediately,
            SettlementAccountId = cashAccId,
            Version = 2,
        };
        expenses.GetByIdAsync(expId, Arg.Any<CancellationToken>()).Returns(expense);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);

        // 1. Unauthorized approver blocked
        var unauthUser = Substitute.For<ICurrentUser>();
        unauthUser.TenantId.Returns(tenant);
        unauthUser.EffectiveTenantId.Returns(tenant);
        unauthUser.IsAuthenticated.Returns(true);
        unauthUser.HasPermission("finance.expenses.approve").Returns(false);

        var unauthScope = new FinanceOperationalScopeGuard(unauthUser, scopeResolver);
        var lifecycleUnauth = new ExpenseLifecycleCommandHandlers(expenses, ids, uow, l, unauthUser, unauthScope);
        var approveRes = await lifecycleUnauth.Handle(new ApproveExpenseCommand("exp"), CancellationToken.None);
        Assert.False(approveRes.IsSuccess);
        Assert.Equal(ErrorCodes.Forbidden, approveRes.Error.Code);

        // 2. Stale RowVersion blocked
        var authUser = Substitute.For<ICurrentUser>();
        authUser.TenantId.Returns(tenant);
        authUser.EffectiveTenantId.Returns(tenant);
        authUser.IsAuthenticated.Returns(true);
        authUser.HasPermission("finance.expenses.approve").Returns(true);
        authUser.HasPermission("finance.expenses.post").Returns(true);
        authUser.HasPermission("finance.expenses.view").Returns(true);

        var authScope = new FinanceOperationalScopeGuard(authUser, scopeResolver);
        var lifecycleAuth = new ExpenseLifecycleCommandHandlers(expenses, ids, uow, l, authUser, authScope);
        var staleRes = await lifecycleAuth.Handle(new ApproveExpenseCommand("exp", RowVersion: 1), CancellationToken.None);
        Assert.False(staleRes.IsSuccess);
        Assert.Equal(ErrorCodes.OperationConflict, staleRes.Error.Code);

        // 3. Duplicate posting blocked when journal already linked or source exists
        expense.Status = ExpenseStatus.Approved;
        journals.ExistsPostedBySourceAsync(tenant, legal, "Finance.Expenses", "EXP-2026-00001", null, Arg.Any<CancellationToken>())
            .Returns(true);
        var postHandler = new PostAndCancelExpenseCommandHandlers(expenses, journals, periods, accounts, ids, uow, l, authUser, authScope);
        var dupPost = await postHandler.Handle(new PostExpenseCommand("exp", "p1", "cash"), CancellationToken.None);
        Assert.False(dupPost.IsSuccess);
        Assert.Equal(ErrorCodes.OperationConflict, dupPost.Error.Code);

        // 4. Cross-tenant attachment download fails closed
        var foreignUser = Substitute.For<ICurrentUser>();
        foreignUser.TenantId.Returns(otherTenant);
        foreignUser.EffectiveTenantId.Returns(otherTenant);
        foreignUser.IsAuthenticated.Returns(true);
        foreignUser.HasPermission("finance.expenses.view").Returns(true);
        var attHandler = new ExpenseAttachmentCommandHandlers(expenses, ids, uow, l, foreignUser, new FinanceOperationalScopeGuard(foreignUser, scopeResolver));
        var attRes = await attHandler.Handle(new GetExpenseAttachmentFileQuery("exp", "exp"), CancellationToken.None);
        Assert.False(attRes.IsSuccess);
        Assert.Equal(ErrorCodes.NotFound, attRes.Error.Code);

        _ = expAccId;
    }
}
