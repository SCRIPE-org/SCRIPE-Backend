namespace Finance.Domain.Accounting;

/// <summary>A debit and credit amount for one journal line.</summary>
public readonly record struct JournalAmount(decimal Debit, decimal Credit);
