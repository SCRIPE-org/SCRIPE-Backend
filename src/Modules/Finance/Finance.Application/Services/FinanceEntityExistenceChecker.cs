using Core.Application.Abstractions;
using Core.Domain.Enums;
using Finance.Application.Authorization;
using Finance.Domain.Interfaces;

namespace Finance.Application.Services;

/// <summary>
/// Validates existence, soft-delete exclusion, tenant boundary, and operational scope (including
/// line-level visibility on consolidated invoices and refunds) for
/// <see cref="FinanceEntityTypeCatalog"/> bounded entities.
/// </summary>
public sealed class FinanceEntityExistenceChecker(
    ICustomerInvoiceRepository invoices,
    ICustomerInvoiceLineRepository invoiceLines,
    IRecordedPaymentRepository payments,
    IPaymentReceiptRepository receipts,
    IPaymentRefundRepository refunds,
    IPaymentRefundLineRepository refundLines,
    FinanceOperationalScopeGuard scopeGuard,
    ICurrentUser currentUser,
    IExpenseCategoryRepository? expenseCategories = null,
    IExpenseRepository? expenses = null
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        FinanceEntityTypeCatalog.CustomerInvoiceKey,
        FinanceEntityTypeCatalog.RecordedPaymentKey,
        FinanceEntityTypeCatalog.PaymentReceiptKey,
        FinanceEntityTypeCatalog.PaymentRefundKey,
        FinanceEntityTypeCatalog.ExpenseCategoryKey,
        FinanceEntityTypeCatalog.ExpenseKey,
    ];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (entityId == Guid.Empty)
            return false;

        var resolvedTenant = tenantId ?? currentUser.EffectiveTenantId ?? currentUser.TenantId;
        if (
            resolvedTenant is not { } effectiveTenantId
            || effectiveTenantId == Guid.Empty
            || !currentUser.CanAccessTenant(effectiveTenantId)
        )
        {
            return false;
        }

        return entityTypeKey.ToLowerInvariant() switch
        {
            FinanceEntityTypeCatalog.CustomerInvoiceKey => await InvoiceExistsInScopeAsync(
                entityId,
                effectiveTenantId,
                ct
            ),
            FinanceEntityTypeCatalog.RecordedPaymentKey => await PaymentExistsInScopeAsync(
                entityId,
                effectiveTenantId,
                ct
            ),
            FinanceEntityTypeCatalog.PaymentReceiptKey => await ReceiptExistsInScopeAsync(
                entityId,
                effectiveTenantId,
                ct
            ),
            FinanceEntityTypeCatalog.PaymentRefundKey => await RefundExistsInScopeAsync(
                entityId,
                effectiveTenantId,
                ct
            ),
            FinanceEntityTypeCatalog.ExpenseCategoryKey => await ExpenseCategoryExistsAsync(
                entityId,
                effectiveTenantId,
                ct
            ),
            FinanceEntityTypeCatalog.ExpenseKey => await ExpenseExistsInScopeAsync(
                entityId,
                effectiveTenantId,
                ct
            ),
            _ => false,
        };
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (entityIds.Count == 0)
            return new HashSet<Guid>();

        var resolvedTenant = tenantId ?? currentUser.EffectiveTenantId ?? currentUser.TenantId;
        if (
            resolvedTenant is not { } effectiveTenantId
            || effectiveTenantId == Guid.Empty
            || !currentUser.CanAccessTenant(effectiveTenantId)
        )
        {
            return new HashSet<Guid>();
        }

        var found = new HashSet<Guid>();
        foreach (var entityId in entityIds.Where(id => id != Guid.Empty).Distinct())
        {
            if (await ExistsAsync(entityTypeKey, entityId, effectiveTenantId, ct))
                found.Add(entityId);
        }

        return found;
    }

    private async Task<bool> InvoiceExistsInScopeAsync(
        Guid invoiceId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var invoice = await invoices.GetByIdAsync(invoiceId, ct);
        if (invoice is null || invoice.IsDeleted || invoice.TenantId != tenantId)
            return false;

        if ((await scopeGuard.EnsureCanAccessInvoiceHeaderAsync(tenantId, invoice, ct)).IsSuccess)
            return true;

        if (invoice.ScopeLevel != OperationalScopeLevel.Consolidated)
            return false;

        var lines = await invoiceLines.GetByInvoiceIdAsync(invoice.Id, ct);
        foreach (var line in lines.Where(l => !l.IsDeleted && l.TenantId == tenantId))
        {
            if ((await scopeGuard.EnsureCanAccessLineAsync(tenantId, invoice, line, ct)).IsSuccess)
                return true;
        }

        return false;
    }

    private async Task<bool> PaymentExistsInScopeAsync(
        Guid paymentId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var payment = await payments.GetByIdAsync(paymentId, ct);
        if (payment is null || payment.IsDeleted || payment.TenantId != tenantId)
            return false;

        return (await scopeGuard.EnsureCanAccessPaymentAsync(tenantId, payment, ct)).IsSuccess;
    }

    private async Task<bool> ReceiptExistsInScopeAsync(
        Guid receiptId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var receipt = await receipts.GetByIdAsync(receiptId, ct);
        if (receipt is null || receipt.IsDeleted || receipt.TenantId != tenantId)
            return false;

        return await PaymentExistsInScopeAsync(receipt.RecordedPaymentId, tenantId, ct);
    }

    private async Task<bool> RefundExistsInScopeAsync(
        Guid refundId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var refund = await refunds.GetByIdAsync(refundId, ct);
        if (refund is null || refund.IsDeleted || refund.TenantId != tenantId)
            return false;

        if (!await PaymentExistsInScopeAsync(refund.RecordedPaymentId, tenantId, ct))
            return false;

        var invoice = await invoices.GetByIdAsync(refund.CustomerInvoiceId, ct);
        if (invoice is null || invoice.IsDeleted || invoice.TenantId != tenantId)
            return false;

        var rLines = await refundLines.GetByRefundIdAsync(refund.Id, ct);
        var activeRefundLines = rLines.Where(l => !l.IsDeleted && l.TenantId == tenantId).ToArray();
        if (
            invoice.ScopeLevel == OperationalScopeLevel.Consolidated
            && activeRefundLines.Length > 0
        )
        {
            var invLines = (await invoiceLines.GetByInvoiceIdAsync(invoice.Id, ct))
                .Where(l => !l.IsDeleted && l.TenantId == tenantId)
                .ToDictionary(l => l.Id);
            foreach (var rl in activeRefundLines)
            {
                if (
                    invLines.TryGetValue(rl.CustomerInvoiceLineId, out var invLine)
                    && (
                        await scopeGuard.EnsureCanAccessLineAsync(tenantId, invoice, invLine, ct)
                    ).IsSuccess
                )
                {
                    return true;
                }
            }

            return false;
        }

        return (
            await scopeGuard.EnsureCanAccessInvoiceHeaderAsync(tenantId, invoice, ct)
        ).IsSuccess;
    }

    private async Task<bool> ExpenseCategoryExistsAsync(
        Guid categoryId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (expenseCategories is null)
            return false;

        var category = await expenseCategories.GetByIdAsync(categoryId, ct);
        return category is not null && !category.IsDeleted && category.TenantId == tenantId;
    }

    private async Task<bool> ExpenseExistsInScopeAsync(
        Guid expenseId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (expenses is null)
            return false;

        var expense = await expenses.GetByIdAsync(expenseId, ct);
        if (expense is null || expense.IsDeleted || expense.TenantId != tenantId)
            return false;

        return (
            await scopeGuard.EnsureCanAccessScopeAsync(
                tenantId,
                expense.BranchId,
                null,
                expense.DepartmentId,
                null,
                null,
                ct
            )
        ).IsSuccess;
    }
}
