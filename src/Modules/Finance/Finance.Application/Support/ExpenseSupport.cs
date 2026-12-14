using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.DTOs;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Expenses;
using Finance.Domain.Interfaces;

namespace Finance.Application.Commands;

internal static partial class ExpenseSupport
{
    private const int MaxLinesPerExpense = 100;

    public static Result<decimal> ComputeValidatedTotals(
        decimal taxAmount,
        IReadOnlyList<ExpenseLineRequest>? rawLines,
        ILocalizer l
    )
    {
        if (
            taxAmount < 0m
            || !FinanceHandlerSupport.FitsFinanceDecimalStorage(taxAmount)
            || rawLines is null
            || rawLines.Count == 0
            || rawLines.Count > MaxLinesPerExpense
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseInvalidFields"]);
        }

        decimal subtotal = 0m;
        foreach (var line in rawLines)
        {
            if (line.Amount <= 0m || !FinanceHandlerSupport.FitsFinanceDecimalStorage(line.Amount))
                return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseLineAmountInvalid"]);
            subtotal += line.Amount;
        }

        var total = subtotal + taxAmount;
        if (!FinanceHandlerSupport.FitsFinanceDecimalStorage(subtotal)
            || !FinanceHandlerSupport.FitsFinanceDecimalStorage(total)
            || total <= 0m)
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseInvalidFields"]);
        }

        return subtotal;
    }

    public static async Task<Result<ResolvedExpenseInputs>> ValidateAndBuildAsync(
        IExpenseCategoryRepository categories,
        IAccountingAccountRepository accounts,
        IBranchReader? branches,
        IDepartmentReader? departments,
        IIdEncryptionService ids,
        ILocalizer l,
        Guid tenantId,
        Guid legalEntityId,
        Guid expenseId,
        DateOnly expenseDate,
        string? description,
        string? rawCategoryId,
        string? payeeName,
        string? referenceNumber,
        string? currencyCode,
        decimal taxAmount,
        ExpensePaymentMode paymentMode,
        string? rawSettlementAccountId,
        string? rawTaxAccountId,
        string? rawBranchId,
        string? rawDepartmentId,
        IReadOnlyList<ExpenseLineRequest>? rawLines,
        CancellationToken ct
    )
    {
        if (
            expenseDate == default
            || string.IsNullOrWhiteSpace(description)
            || description.Trim().Length > 500
            || (!string.IsNullOrWhiteSpace(payeeName) && payeeName.Trim().Length > 200)
            || (!string.IsNullOrWhiteSpace(referenceNumber) && referenceNumber.Trim().Length > 120)
            || !JournalEntryCommandSupport.IsIsoCurrency(currencyCode)
            || !Enum.IsDefined(paymentMode)
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseInvalidFields"]);
        }

        var totalsRes = ComputeValidatedTotals(taxAmount, rawLines, l);
        if (!totalsRes.IsSuccess)
            return totalsRes.Error;

        var categoryId = ids.TryDecrypt(rawCategoryId ?? string.Empty);
        if (!categoryId.HasValue || categoryId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryInvalid"]);

        var headerCategory = await categories.GetByIdAsync(categoryId.Value, ct);
        if (
            headerCategory is null
            || headerCategory.TenantId != tenantId
            || headerCategory.LegalEntityId != legalEntityId
            || headerCategory.IsDeleted
            || !headerCategory.IsActive
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryInvalid"]);
        }

        var headerOrg = await ValidateOrgDimensionsAsync(
            branches, departments, ids, l, tenantId, rawBranchId, rawDepartmentId, ct
        );
        if (!headerOrg.IsSuccess)
            return headerOrg.Error;

        var settlementRes = await ResolveSettlementAccountAsync(
            accounts, ids, l, tenantId, legalEntityId, paymentMode, rawSettlementAccountId, required: false, ct
        );
        if (!settlementRes.IsSuccess)
            return settlementRes.Error;

        var taxAccRes = await ResolveTaxAccountAsync(
            accounts, ids, l, tenantId, legalEntityId, taxAmount, rawTaxAccountId, ct
        );
        if (!taxAccRes.IsSuccess)
            return taxAccRes.Error;

        var resolvedCategories = new Dictionary<Guid, ExpenseCategory> { [headerCategory.Id] = headerCategory };
        var resolvedAccounts = new Dictionary<Guid, AccountingAccount>();
        var builtLines = new List<ExpenseLine>(rawLines!.Count);

        for (var i = 0; i < rawLines.Count; i++)
        {
            var line = rawLines[i];
            if (!string.IsNullOrWhiteSpace(line.Description) && line.Description.Trim().Length > 300)
                return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseInvalidFields"]);

            Guid effectiveLineCatId = headerCategory.Id;
            if (!string.IsNullOrWhiteSpace(line.CategoryId))
            {
                var catRes = ids.TryDecrypt(line.CategoryId);
                if (!catRes.HasValue || catRes == Guid.Empty)
                    return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryInvalid"]);
                effectiveLineCatId = catRes.Value;
                if (!resolvedCategories.TryGetValue(effectiveLineCatId, out var lineCat))
                {
                    lineCat = await categories.GetByIdAsync(effectiveLineCatId, ct);
                    if (
                        lineCat is null
                        || lineCat.TenantId != tenantId
                        || lineCat.LegalEntityId != legalEntityId
                        || lineCat.IsDeleted
                        || !lineCat.IsActive
                    )
                    {
                        return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryInvalid"]);
                    }
                    resolvedCategories[effectiveLineCatId] = lineCat;
                }
            }

            var lineCategory = resolvedCategories[effectiveLineCatId];
            Guid effectiveAccountId = lineCategory.DefaultExpenseAccountId;
            if (!string.IsNullOrWhiteSpace(line.ExpenseAccountId))
            {
                var accRes = ids.TryDecrypt(line.ExpenseAccountId);
                if (!accRes.HasValue || accRes == Guid.Empty)
                    return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryAccountInvalid"]);
                effectiveAccountId = accRes.Value;
            }

            if (!resolvedAccounts.TryGetValue(effectiveAccountId, out var expAccount))
            {
                expAccount = await accounts.GetByIdAsync(effectiveAccountId, ct);
                if (
                    expAccount is null
                    || expAccount.TenantId != tenantId
                    || expAccount.LegalEntityId != legalEntityId
                    || expAccount.IsDeleted
                    || !expAccount.IsActive
                    || !expAccount.IsPostable
                    || expAccount.AccountType != (int)AccountingAccountType.Expense
                )
                {
                    return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseCategoryAccountInvalid"]);
                }
                resolvedAccounts[effectiveAccountId] = expAccount;
            }

            var lineOrg = await ValidateOrgDimensionsAsync(
                branches, departments, ids, l, tenantId, line.BranchId, line.DepartmentId, ct
            );
            if (!lineOrg.IsSuccess)
                return lineOrg.Error;

            var lineDept = lineOrg.Value.DepartmentId ?? (lineOrg.Value.BranchId.HasValue ? null : headerOrg.Value.DepartmentId);
            var lineBranch = lineOrg.Value.BranchId ?? headerOrg.Value.BranchId;

            builtLines.Add(
                new ExpenseLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ExpenseId = expenseId,
                    LegalEntityId = legalEntityId,
                    LineNumber = i + 1,
                    CategoryId = effectiveLineCatId,
                    ExpenseAccountId = effectiveAccountId,
                    BranchId = lineBranch,
                    DepartmentId = lineDept,
                    Description = FinanceHandlerSupport.NormalizeOptional(line.Description, 300),
                    Amount = line.Amount,
                }
            );
        }

        return new ResolvedExpenseInputs(
            headerCategory.Id,
            headerOrg.Value.BranchId,
            headerOrg.Value.DepartmentId,
            settlementRes.Value,
            taxAccRes.Value,
            totalsRes.Value,
            totalsRes.Value + taxAmount,
            builtLines
        );
    }

    internal sealed record ResolvedExpenseInputs(
        Guid CategoryId,
        Guid? BranchId,
        Guid? DepartmentId,
        Guid? SettlementAccountId,
        Guid? TaxAccountId,
        decimal SubtotalAmount,
        decimal TotalAmount,
        List<ExpenseLine> Lines
    );
}
