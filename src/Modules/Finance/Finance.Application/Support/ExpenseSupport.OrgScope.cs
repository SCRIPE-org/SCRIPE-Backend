using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Domain.Accounting;
using Finance.Domain.Expenses;
using Finance.Domain.Interfaces;

namespace Finance.Application.Commands;

internal static partial class ExpenseSupport
{
    public static async Task<Result<Guid?>> ResolveSettlementAccountAsync(
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        ILocalizer l,
        Guid tenantId,
        Guid legalEntityId,
        ExpensePaymentMode paymentMode,
        string? rawSettlementAccountId,
        bool required,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(rawSettlementAccountId))
        {
            return required
                ? Error.Validation(ErrorCodes.Required, l["finance.expenseSettlementAccountInvalid"])
                : Result<Guid?>.Success((Guid?)null);
        }

        var id = ids.TryDecrypt(rawSettlementAccountId);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseSettlementAccountInvalid"]);

        var acc = await accounts.GetByIdAsync(id.Value, ct);
        var expectedType = paymentMode == ExpensePaymentMode.PaidImmediately
            ? (int)AccountingAccountType.Asset
            : (int)AccountingAccountType.Liability;

        if (
            acc is null
            || acc.TenantId != tenantId
            || acc.LegalEntityId != legalEntityId
            || acc.IsDeleted
            || !acc.IsActive
            || !acc.IsPostable
            || acc.AccountType != expectedType
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseSettlementAccountInvalid"]);
        }

        return Result<Guid?>.Success((Guid?)acc.Id);
    }

    private static async Task<Result<Guid?>> ResolveTaxAccountAsync(
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        ILocalizer l,
        Guid tenantId,
        Guid legalEntityId,
        decimal taxAmount,
        string? rawTaxAccountId,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(rawTaxAccountId))
        {
            return taxAmount > 0m
                ? Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseTaxAccountInvalid"])
                : Result<Guid?>.Success((Guid?)null);
        }

        var decryptedTax = ids.TryDecrypt(rawTaxAccountId);
        if (!decryptedTax.HasValue || decryptedTax == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseTaxAccountInvalid"]);

        var taxAcc = await accounts.GetByIdAsync(decryptedTax.Value, ct);
        if (
            taxAcc is null
            || taxAcc.TenantId != tenantId
            || taxAcc.LegalEntityId != legalEntityId
            || taxAcc.IsDeleted
            || !taxAcc.IsActive
            || !taxAcc.IsPostable
            || (
                taxAcc.AccountType != (int)AccountingAccountType.Asset
                && taxAcc.AccountType != (int)AccountingAccountType.Expense
            )
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.expenseTaxAccountInvalid"]);
        }

        return Result<Guid?>.Success((Guid?)taxAcc.Id);
    }

    private static async Task<Result<(Guid? BranchId, Guid? DepartmentId)>> ValidateOrgDimensionsAsync(
        IBranchReader? branches,
        IDepartmentReader? departments,
        IIdEncryptionService ids,
        ILocalizer l,
        Guid tenantId,
        string? rawBranchId,
        string? rawDepartmentId,
        CancellationToken ct
    )
    {
        var branchRes = FinanceHandlerSupport.ResolveOptionalId(rawBranchId, ids, l);
        if (!branchRes.IsSuccess)
            return branchRes.Error;

        var deptRes = FinanceHandlerSupport.ResolveOptionalId(rawDepartmentId, ids, l);
        if (!deptRes.IsSuccess)
            return deptRes.Error;

        var branchId = branchRes.Value;
        var departmentId = deptRes.Value;

        if (departmentId.HasValue)
        {
            if (departments is null)
                return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeDepartmentNotFound"]);

            var dept = await departments.GetByIdAsync(tenantId, departmentId.Value, ct);
            if (!dept.IsSuccess || dept.Value.BranchId == Guid.Empty)
                return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeDepartmentNotFound"]);

            if (branchId.HasValue && branchId.Value != dept.Value.BranchId)
                return Error.Validation(ErrorCodes.InvalidFormat, l["finance.invalidId"]);

            branchId ??= dept.Value.BranchId;
        }

        if (branchId.HasValue)
        {
            if (branches is null)
                return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeBranchNotFound"]);

            var br = await branches.GetByIdAsync(tenantId, branchId.Value, ct);
            if (!br.IsSuccess)
                return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeBranchNotFound"]);
        }

        return (branchId, departmentId);
    }
}
