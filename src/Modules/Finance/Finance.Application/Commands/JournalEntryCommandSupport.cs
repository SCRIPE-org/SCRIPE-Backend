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
}
