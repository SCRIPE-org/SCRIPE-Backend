namespace Finance.Domain.Accounting;

/// <summary>Lifecycle status of a legal-entity scoped journal entry.</summary>
public enum JournalEntryStatus
{
    Draft = 1,
    Posted = 2,
    Reversed = 3,
    Approved = 4,
}
