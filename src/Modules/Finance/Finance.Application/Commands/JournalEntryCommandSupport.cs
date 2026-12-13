using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.DTOs;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;

namespace Finance.Application.Commands;

internal static class JournalEntryCommandSupport
{
    private const int MaxLinesPerEntry = 200;

    public static bool IsIsoCurrency(string? currencyCode) =>
        !string.IsNullOrWhiteSpace(currencyCode)
        && currencyCode.Trim().Length == 3
        && currencyCode.Trim().All(char.IsLetter);

    public static Result<(string? Module, string? Reference)> NormalizeSource(
        string? sourceModule,
        string? sourceReference,
        ILocalizer l
    )
    {
        var mod = FinanceHandlerSupport.NormalizeOptional(sourceModule, 80);
        var srcRef = FinanceHandlerSupport.NormalizeOptional(sourceReference, 120);
        if ((sourceModule is not null && sourceModule.Trim().Length > 80) ||
            (sourceReference is not null && sourceReference.Trim().Length > 120) ||
            (mod is null) != (srcRef is null))
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalInvalidFields"]);
        }

        return (mod, srcRef);
    }

    public static async Task<Result<(Guid PeriodId, List<JournalEntryLine> Lines, decimal TotalDebit, decimal TotalCredit)>> ValidateAndBuildLinesAsync(
        IAccountingPeriodRepository periods,
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        ILocalizer l,
        Guid tenantId,
        Guid legalEntityId,
        string? rawPeriodId,
        string? entryNumber,
        DateOnly entryDate,
        string? description,
        string? currencyCode,
        string? reference,
        IReadOnlyList<JournalEntryLineRequest>? rawLines,
        Guid journalEntryId,
        IBranchReader? branches,
        IDepartmentReader? departments,
        CancellationToken ct
    )
    {
        if (
            string.IsNullOrWhiteSpace(entryNumber)
            || entryNumber.Trim().Length > 50
            || string.IsNullOrWhiteSpace(description)
            || description.Trim().Length > 500
            || (!string.IsNullOrWhiteSpace(reference) && reference.Trim().Length > 120)
            || !IsIsoCurrency(currencyCode)
            || rawLines is null
            || rawLines.Count < 2
            || rawLines.Count > MaxLinesPerEntry
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalInvalidFields"]);
        }

        var periodId = ids.TryDecrypt(rawPeriodId ?? string.Empty);
        if (!periodId.HasValue || periodId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalPeriodInvalid"]);

        var period = await periods.GetByIdAsync(periodId.Value, ct);
        if (
            period is null
            || period.TenantId != tenantId
            || period.LegalEntityId != legalEntityId
            || !period.IsOpenForPosting
        )
        {
            return Error.Conflict(ErrorCodes.OperationConflict, l["finance.journalPeriodInvalid"]);
        }

        if (entryDate < period.StartDate || entryDate > period.EndDate)
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalDateOutsidePeriod"]);

        var amounts = new List<JournalAmount>(rawLines.Count);
        var builtLines = new List<JournalEntryLine>(rawLines.Count);
        decimal totalDebit = 0m;
        decimal totalCredit = 0m;
        var resolvedAccounts = new Dictionary<Guid, AccountingAccount>();
        var validatedBranches = new HashSet<Guid>();
        var departmentBranchMap = new Dictionary<Guid, Guid>();

        for (var i = 0; i < rawLines.Count; i++)
        {
            var line = rawLines[i];
            if (
                !FinanceHandlerSupport.FitsFinanceDecimalStorage(line.DebitAmount)
                || !FinanceHandlerSupport.FitsFinanceDecimalStorage(line.CreditAmount)
                || (!string.IsNullOrWhiteSpace(line.Description) && line.Description.Trim().Length > 300)
            )
            {
                return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalInvalidFields"]);
            }

            var accountId = ids.TryDecrypt(line.AccountingAccountId ?? string.Empty);
            if (!accountId.HasValue || accountId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalAccountInvalid"]);

            if (!resolvedAccounts.TryGetValue(accountId.Value, out var account))
            {
                account = await accounts.GetByIdAsync(accountId.Value, ct);
                if (
                    account is null
                    || account.TenantId != tenantId
                    || account.LegalEntityId != legalEntityId
                    || account.IsDeleted
                    || !account.IsActive
                    || !account.IsPostable
                )
                {
                    return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalAccountInvalid"]);
                }
                resolvedAccounts[accountId.Value] = account;
            }

            var branchRes = FinanceHandlerSupport.ResolveOptionalId(line.BranchId, ids, l);
            if (!branchRes.IsSuccess)
                return branchRes.Error;

            var deptRes = FinanceHandlerSupport.ResolveOptionalId(line.DepartmentId, ids, l);
            if (!deptRes.IsSuccess)
                return deptRes.Error;

            var branchId = branchRes.Value;
            var departmentId = deptRes.Value;
            if (departmentId.HasValue)
            {
                if (!departmentBranchMap.TryGetValue(departmentId.Value, out var deptBranch))
                {
                    if (departments is null)
                        return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeDepartmentNotFound"]);
                    var dept = await departments.GetByIdAsync(tenantId, departmentId.Value, ct);
                    if (!dept.IsSuccess || dept.Value.BranchId == Guid.Empty)
                        return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeDepartmentNotFound"]);
                    deptBranch = dept.Value.BranchId;
                    departmentBranchMap[departmentId.Value] = deptBranch;
                }
                if (branchId.HasValue && branchId.Value != deptBranch)
                    return Error.Validation(ErrorCodes.InvalidFormat, l["finance.invalidId"]);
                branchId ??= deptBranch;
            }

            if (branchId.HasValue && !validatedBranches.Contains(branchId.Value))
            {
                if (branches is null)
                    return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeBranchNotFound"]);
                var br = await branches.GetByIdAsync(tenantId, branchId.Value, ct);
                if (!br.IsSuccess)
                    return Error.NotFound(ErrorCodes.NotFound, l["finance.scopeBranchNotFound"]);
                validatedBranches.Add(branchId.Value);
            }

            amounts.Add(new JournalAmount(line.DebitAmount, line.CreditAmount));
            totalDebit += line.DebitAmount;
            totalCredit += line.CreditAmount;

            builtLines.Add(
                new JournalEntryLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    JournalEntryId = journalEntryId,
                    LegalEntityId = legalEntityId,
                    AccountingAccountId = accountId.Value,
                    BranchId = branchId,
                    DepartmentId = departmentId,
                    LineNumber = i + 1,
                    Description = string.IsNullOrWhiteSpace(line.Description) ? null : line.Description.Trim(),
                    DebitAmount = line.DebitAmount,
                    CreditAmount = line.CreditAmount,
                }
            );
        }

        if (JournalBalanceValidator.Validate(amounts) != JournalBalanceError.None)
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalUnbalanced"]);

        return (periodId.Value, builtLines, totalDebit, totalCredit);
    }

    public static async Task<Result<(AccountingPeriod Period, IReadOnlyList<JournalEntryLine> Lines)>> ValidateEntryForPostingAsync(
        IAccountingPeriodRepository periods,
        IAccountingAccountRepository accounts,
        IJournalEntryRepository journals,
        ILocalizer l,
        Guid tenantId,
        JournalEntry entry,
        CancellationToken ct
    )
    {
        var period = await periods.GetByIdAsync(entry.AccountingPeriodId, ct);
        if (
            period is null
            || period.TenantId != tenantId
            || period.LegalEntityId != entry.LegalEntityId
            || !period.IsOpenForPosting
        )
        {
            return Error.Conflict(ErrorCodes.OperationConflict, l["finance.journalPeriodInvalid"]);
        }

        if (entry.EntryDate < period.StartDate || entry.EntryDate > period.EndDate)
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalDateOutsidePeriod"]);

        if (
            !string.IsNullOrWhiteSpace(entry.SourceModule)
            && !string.IsNullOrWhiteSpace(entry.SourceReference)
            && await journals.ExistsPostedBySourceAsync(
                tenantId,
                entry.LegalEntityId,
                entry.SourceModule,
                entry.SourceReference,
                entry.Id,
                ct
            )
        )
        {
            return Error.Conflict(ErrorCodes.OperationConflict, l["finance.journalDuplicateSource"]);
        }

        var lines = await journals.GetLinesAsync(tenantId, entry.Id, ct);
        if (lines.Count < 2)
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalUnbalanced"]);

        var accountIds = lines.Select(x => x.AccountingAccountId).Distinct().ToArray();
        var accountMap = (await accounts.GetByIdsAsync(tenantId, accountIds, ct)).ToDictionary(x => x.Id);
        var amounts = new List<JournalAmount>(lines.Count);

        foreach (var line in lines)
        {
            if (
                !FinanceHandlerSupport.FitsFinanceDecimalStorage(line.DebitAmount)
                || !FinanceHandlerSupport.FitsFinanceDecimalStorage(line.CreditAmount)
            )
            {
                return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalInvalidFields"]);
            }

            if (
                !accountMap.TryGetValue(line.AccountingAccountId, out var acc)
                || acc.LegalEntityId != entry.LegalEntityId
                || acc.IsDeleted
                || !acc.IsActive
                || !acc.IsPostable
            )
            {
                return Error.Conflict(ErrorCodes.OperationConflict, l["finance.journalAccountInvalid"]);
            }

            amounts.Add(new JournalAmount(line.DebitAmount, line.CreditAmount));
        }

        if (JournalBalanceValidator.Validate(amounts) != JournalBalanceError.None)
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.journalUnbalanced"]);

        return (period, lines);
    }
}
