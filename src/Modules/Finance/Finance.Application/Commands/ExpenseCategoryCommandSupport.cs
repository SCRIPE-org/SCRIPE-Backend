using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;

namespace Finance.Application.Commands;

internal static class ExpenseCategoryCommandSupport
{
    public static async Task<Result<(Guid AccountId, Guid? ParentId)>> ValidateCategoryFieldsAsync(
        IAccountingAccountRepository accounts,
        IExpenseCategoryRepository categories,
        IIdEncryptionService ids,
        ILocalizer l,
        Guid tenantId,
        Guid legalEntityId,
        Guid? selfCategoryId,
        string? code,
        string? nameEn,
        string? nameAr,
        string? description,
        string? rawParentCategoryId,
        string? rawDefaultAccountId,
        CancellationToken ct
    )
    {
        if (
            string.IsNullOrWhiteSpace(code)
            || code.Trim().Length > 40
            || string.IsNullOrWhiteSpace(nameEn)
            || nameEn.Trim().Length > 200
            || string.IsNullOrWhiteSpace(nameAr)
            || nameAr.Trim().Length > 200
            || (!string.IsNullOrWhiteSpace(description) && description.Trim().Length > 500)
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryInvalidFields"]);
        }

        var accountId = ids.TryDecrypt(rawDefaultAccountId ?? string.Empty);
        if (!accountId.HasValue || accountId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryAccountInvalid"]);

        var account = await accounts.GetByIdAsync(accountId.Value, ct);
        if (
            account is null
            || account.TenantId != tenantId
            || account.LegalEntityId != legalEntityId
            || account.IsDeleted
            || !account.IsActive
            || !account.IsPostable
            || account.AccountType != (int)AccountingAccountType.Expense
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryAccountInvalid"]);
        }

        var parentRes = FinanceHandlerSupport.ResolveOptionalId(rawParentCategoryId, ids, l);
        if (!parentRes.IsSuccess)
            return parentRes.Error;

        var parentId = parentRes.Value;
        if (parentId.HasValue)
        {
            if (selfCategoryId.HasValue && parentId.Value == selfCategoryId.Value)
                return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryHierarchyInvalid"]);

            var visited = new HashSet<Guid>();
            if (selfCategoryId.HasValue)
                visited.Add(selfCategoryId.Value);

            var nextParent = parentId;
            while (nextParent.HasValue)
            {
                if (!visited.Add(nextParent.Value) || visited.Count > 100)
                    return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryHierarchyInvalid"]);

                var parent = await categories.GetByIdAsync(nextParent.Value, ct);
                if (
                    parent is null
                    || parent.TenantId != tenantId
                    || parent.LegalEntityId != legalEntityId
                    || parent.IsDeleted
                    || !parent.IsActive
                )
                {
                    return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryParentInvalid"]);
                }

                nextParent = parent.ParentCategoryId;
            }
        }

        return (accountId.Value, parentId);
    }
}
