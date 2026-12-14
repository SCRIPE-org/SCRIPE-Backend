using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Expenses;

namespace Finance.Application.Commands;

public sealed partial class PostAndCancelExpenseCommandHandlers
{
    private async Task<Result<AccountingPeriod>> ResolveOpenPeriodAsync(
        Guid tenantId,
        Guid legalEntityId,
        DateOnly expenseDate,
        string? rawPeriodId,
        CancellationToken ct
    )
    {
        AccountingPeriod? period;
        if (!string.IsNullOrWhiteSpace(rawPeriodId))
        {
            var periodId = _ids.TryDecrypt(rawPeriodId);
            if (!periodId.HasValue || periodId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.journalPeriodInvalid"]);
            period = await _periods.GetByIdAsync(periodId.Value, ct);
        }
        else
        {
            period = await _periods.GetOpenForDateAsync(tenantId, legalEntityId, expenseDate, ct);
        }

        if (period is null || period.TenantId != tenantId || period.LegalEntityId != legalEntityId || !period.IsOpenForPosting)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalPeriodInvalid"]);

        if (expenseDate < period.StartDate || expenseDate > period.EndDate)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.journalDateOutsidePeriod"]);

        return period;
    }

    private async Task<Result<Guid>> ResolvePostSettlementAccountAsync(
        Guid tenantId,
        Expense expense,
        string? requestSettlementId,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(requestSettlementId))
        {
            var resolved = await ExpenseSupport.ResolveSettlementAccountAsync(
                _accounts, _ids, _l, tenantId, expense.LegalEntityId, expense.PaymentMode, requestSettlementId, true, ct
            );
            return resolved.IsSuccess && resolved.Value.HasValue
                ? Result<Guid>.Success(resolved.Value.Value)
                : resolved.Error;
        }

        if (!expense.SettlementAccountId.HasValue)
            return Error.Validation(ErrorCodes.Required, _l["finance.expenseSettlementAccountInvalid"]);

        var acc = await _accounts.GetByIdAsync(expense.SettlementAccountId.Value, ct);
        var expectedType = expense.PaymentMode == ExpensePaymentMode.PaidImmediately
            ? (int)AccountingAccountType.Asset
            : (int)AccountingAccountType.Liability;

        if (acc is null || acc.TenantId != tenantId || acc.LegalEntityId != expense.LegalEntityId || acc.IsDeleted || !acc.IsActive || !acc.IsPostable || acc.AccountType != expectedType)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.expenseSettlementAccountInvalid"]);

        return acc.Id;
    }

    private async Task<Result<(JournalEntry Entry, List<JournalEntryLine> Lines)>> BuildBalancedJournalAsync(
        Guid tenantId,
        Expense expense,
        AccountingPeriod period,
        Guid settlementAccountId,
        IReadOnlyList<ExpenseLine> expenseLines,
        CancellationToken ct
    )
    {
        var reqAccountIds = expenseLines.Select(l => l.ExpenseAccountId).ToList();
        if (expense.TaxAmount > 0m)
        {
            if (!expense.TaxAccountId.HasValue)
                return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.expenseTaxAccountInvalid"]);
            reqAccountIds.Add(expense.TaxAccountId.Value);
        }

        var accountsMap = (await _accounts.GetByIdsAsync(tenantId, reqAccountIds.Distinct().ToArray(), ct))
            .ToDictionary(x => x.Id);

        var entryId = Guid.NewGuid();
        var entryNumber = $"JE-{expense.ExpenseNumber}"[..Math.Min(50, $"JE-{expense.ExpenseNumber}".Length)];
        if (await _journals.ExistsByNumberAsync(tenantId, expense.LegalEntityId, entryNumber, null, ct))
            entryNumber = $"JE-{expense.ExpenseNumber}-{Guid.NewGuid():N}"[..50];

        var journalLines = new List<JournalEntryLine>(expenseLines.Count + 2);
        var amounts = new List<JournalAmount>(expenseLines.Count + 2);
        var lineNum = 1;

        foreach (var expLine in expenseLines)
        {
            if (!accountsMap.TryGetValue(expLine.ExpenseAccountId, out var acc) ||
                acc.LegalEntityId != expense.LegalEntityId || acc.IsDeleted || !acc.IsActive || !acc.IsPostable ||
                acc.AccountType != (int)AccountingAccountType.Expense)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.journalAccountInvalid"]);
            }

            journalLines.Add(new JournalEntryLine
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                JournalEntryId = entryId,
                LegalEntityId = expense.LegalEntityId,
                AccountingAccountId = expLine.ExpenseAccountId,
                BranchId = expLine.BranchId ?? expense.BranchId,
                DepartmentId = expLine.DepartmentId ?? expense.DepartmentId,
                LineNumber = lineNum++,
                Description = expLine.Description ?? expense.Description[..Math.Min(300, expense.Description.Length)],
                DebitAmount = expLine.Amount,
                CreditAmount = 0m,
            });
            amounts.Add(new JournalAmount(expLine.Amount, 0m));
        }

        if (expense.TaxAmount > 0m && expense.TaxAccountId.HasValue)
        {
            if (!accountsMap.TryGetValue(expense.TaxAccountId.Value, out var taxAcc) ||
                taxAcc.LegalEntityId != expense.LegalEntityId || taxAcc.IsDeleted || !taxAcc.IsActive || !taxAcc.IsPostable)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.expenseTaxAccountInvalid"]);
            }

            journalLines.Add(new JournalEntryLine
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                JournalEntryId = entryId,
                LegalEntityId = expense.LegalEntityId,
                AccountingAccountId = taxAcc.Id,
                BranchId = expense.BranchId,
                DepartmentId = expense.DepartmentId,
                LineNumber = lineNum++,
                Description = $"Tax on {expense.ExpenseNumber}",
                DebitAmount = expense.TaxAmount,
                CreditAmount = 0m,
            });
            amounts.Add(new JournalAmount(expense.TaxAmount, 0m));
        }

        journalLines.Add(new JournalEntryLine
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            JournalEntryId = entryId,
            LegalEntityId = expense.LegalEntityId,
            AccountingAccountId = settlementAccountId,
            BranchId = expense.BranchId,
            DepartmentId = expense.DepartmentId,
            LineNumber = lineNum,
            Description = expense.PayeeName ?? expense.Description[..Math.Min(300, expense.Description.Length)],
            DebitAmount = 0m,
            CreditAmount = expense.TotalAmount,
        });
        amounts.Add(new JournalAmount(0m, expense.TotalAmount));

        if (JournalBalanceValidator.Validate(amounts) != JournalBalanceError.None)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.journalUnbalanced"]);

        var utcNow = DateTime.UtcNow;
        var entry = new JournalEntry
        {
            Id = entryId,
            TenantId = tenantId,
            LegalEntityId = expense.LegalEntityId,
            AccountingPeriodId = period.Id,
            EntryNumber = entryNumber,
            EntryDate = expense.ExpenseDate,
            Description = $"{expense.ExpenseNumber}: {expense.Description}"[..Math.Min(500, $"{expense.ExpenseNumber}: {expense.Description}".Length)],
            CurrencyCode = expense.CurrencyCode,
            Reference = expense.ReferenceNumber ?? expense.ExpenseNumber,
            SourceModule = SourceModuleName,
            SourceReference = expense.ExpenseNumber,
            Status = JournalEntryStatus.Posted,
            TotalDebit = expense.TotalAmount,
            TotalCredit = expense.TotalAmount,
            ApprovedAt = expense.ApprovedAt ?? utcNow,
            ApprovedBy = expense.ApprovedBy ?? _currentUser.Id,
            PostedAt = utcNow,
            PostedBy = _currentUser.Id,
        };

        return (entry, journalLines);
    }

    private async Task<Result<JournalEntry>> BuildAndAttachReversalJournalAsync(
        Guid tenantId,
        Expense expense,
        string reason,
        string? rawReversalPeriodId,
        DateOnly? rawReversalDate,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var original = await _journals.GetByIdAsync(expense.JournalEntryId!.Value, ct);
        if (original is null || original.TenantId != tenantId || original.Status != JournalEntryStatus.Posted || original.ReversedByEntryId.HasValue)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalCannotReverse"]);

        var reversalDate = rawReversalDate ?? original.EntryDate;
        var targetPeriodRes = await ResolveOpenPeriodAsync(
            tenantId,
            original.LegalEntityId,
            reversalDate,
            string.IsNullOrWhiteSpace(rawReversalPeriodId) ? _ids.Encrypt(original.AccountingPeriodId) : rawReversalPeriodId,
            ct
        );
        if (!targetPeriodRes.IsSuccess)
            return targetPeriodRes.Error;

        var originalLines = await _journals.GetLinesAsync(tenantId, original.Id, ct);
        if (originalLines.Count < 2)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.journalUnbalanced"]);

        var reversalNumber = original.EntryNumber.Length > 40 ? $"{original.EntryNumber[..40]}-REV" : $"{original.EntryNumber}-REV";
        if (await _journals.ExistsByNumberAsync(tenantId, original.LegalEntityId, reversalNumber, null, ct))
            reversalNumber = $"{reversalNumber[..Math.Min(reversalNumber.Length, 41)]}-{Guid.NewGuid():N}"[..48];

        var reversalId = Guid.NewGuid();
        var reversal = new JournalEntry
        {
            Id = reversalId,
            TenantId = tenantId,
            LegalEntityId = original.LegalEntityId,
            AccountingPeriodId = targetPeriodRes.Value.Id,
            EntryNumber = reversalNumber,
            EntryDate = reversalDate,
            Description = $"Reversal of {original.EntryNumber}: {reason}"[..Math.Min(500, $"Reversal of {original.EntryNumber}: {reason}".Length)],
            CurrencyCode = original.CurrencyCode,
            Reference = original.Reference,
            SourceModule = ReversalSourceModuleName,
            SourceReference = expense.ExpenseNumber,
            Status = JournalEntryStatus.Posted,
            TotalDebit = original.TotalCredit,
            TotalCredit = original.TotalDebit,
            ApprovedAt = utcNow,
            ApprovedBy = _currentUser.Id,
            PostedAt = utcNow,
            PostedBy = _currentUser.Id,
            ReversalOfEntryId = original.Id,
            ReversalReason = reason,
        };

        var reversalLines = originalLines.Select(line => new JournalEntryLine
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            JournalEntryId = reversalId,
            LegalEntityId = original.LegalEntityId,
            AccountingAccountId = line.AccountingAccountId,
            BranchId = line.BranchId,
            DepartmentId = line.DepartmentId,
            LineNumber = line.LineNumber,
            Description = line.Description,
            DebitAmount = line.CreditAmount,
            CreditAmount = line.DebitAmount,
        }).ToList();

        original.Status = JournalEntryStatus.Reversed;
        original.ReversedByEntryId = reversalId;
        original.Version++;

        await _journals.AddAsync(reversal, ct);
        await _journals.ReplaceLinesAsync(tenantId, reversalId, reversalLines, ct);
        _journals.Update(original);

        return reversal;
    }
}
