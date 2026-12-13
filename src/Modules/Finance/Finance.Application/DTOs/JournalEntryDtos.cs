namespace Finance.Application.DTOs;

/// <summary>Input line item when creating or updating a journal entry.</summary>
public sealed record JournalEntryLineRequest(
    string AccountingAccountId,
    string? Description,
    decimal DebitAmount,
    decimal CreditAmount
);

/// <summary>Rendered line item belonging to a journal entry.</summary>
public sealed record JournalEntryLineResponse(
    string Id,
    int LineNumber,
    string AccountingAccountId,
    string AccountCode,
    string AccountNameEn,
    string AccountNameAr,
    string? Description,
    decimal DebitAmount,
    decimal CreditAmount
);

/// <summary>Summary view of a legal-entity scoped journal entry.</summary>
public sealed record JournalEntryListResponse(
    string Id,
    string LegalEntityId,
    string AccountingPeriodId,
    string PeriodCode,
    string EntryNumber,
    DateOnly EntryDate,
    string Description,
    string CurrencyCode,
    string? Reference,
    int Status,
    decimal TotalDebit,
    decimal TotalCredit,
    DateTime? PostedAt,
    string? ReversalOfEntryId,
    string? ReversedByEntryId,
    long RowVersion
);

/// <summary>Detailed view of a journal entry including its ordered lines.</summary>
public sealed record JournalEntryResponse(
    string Id,
    string LegalEntityId,
    string AccountingPeriodId,
    string PeriodCode,
    string EntryNumber,
    DateOnly EntryDate,
    string Description,
    string CurrencyCode,
    string? Reference,
    int Status,
    decimal TotalDebit,
    decimal TotalCredit,
    DateTime? PostedAt,
    string? PostedBy,
    string? ReversalOfEntryId,
    string? ReversedByEntryId,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    long RowVersion,
    IReadOnlyList<JournalEntryLineResponse> Lines
);

/// <summary>Request payload to create a balanced draft journal entry.</summary>
public sealed record CreateJournalEntryRequest(
    string LegalEntityId,
    string AccountingPeriodId,
    string EntryNumber,
    DateOnly EntryDate,
    string Description,
    string CurrencyCode,
    string? Reference,
    IReadOnlyList<JournalEntryLineRequest> Lines
);

/// <summary>Request payload to update an existing draft journal entry.</summary>
public sealed record UpdateJournalEntryRequest(
    string AccountingPeriodId,
    string EntryNumber,
    DateOnly EntryDate,
    string Description,
    string CurrencyCode,
    string? Reference,
    IReadOnlyList<JournalEntryLineRequest> Lines,
    long RowVersion = 0
);
