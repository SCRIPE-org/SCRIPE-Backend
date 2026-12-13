namespace Finance.Domain.Accounting;

/// <summary>Validates journal amounts without rounding or changing the recorded values.</summary>
public static class JournalBalanceValidator
{
    public static JournalBalanceError Validate(IReadOnlyList<JournalAmount> lines)
    {
        if (lines.Count < 2)
            return JournalBalanceError.InsufficientLines;

        decimal debits = 0;
        decimal credits = 0;
        foreach (var line in lines)
        {
            if (line.Debit < 0 || line.Credit < 0 || (line.Debit > 0) == (line.Credit > 0))
                return JournalBalanceError.InvalidLine;

            try
            {
                debits = checked(debits + line.Debit);
                credits = checked(credits + line.Credit);
            }
            catch (OverflowException)
            {
                return JournalBalanceError.AmountOverflow;
            }
        }

        return debits == credits ? JournalBalanceError.None : JournalBalanceError.Unbalanced;
    }
}
