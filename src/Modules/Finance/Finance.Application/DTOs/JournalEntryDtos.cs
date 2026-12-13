namespace Finance.Application.DTOs;

/// <summary>Input line item when creating or updating a journal entry.</summary>
public sealed record JournalEntryLineRequest(
    string AccountingAccountId,
    string? Description,
    decimal DebitAmount,
    decimal CreditAmount,
    string? BranchId = null,
    string? DepartmentId = null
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
    decimal CreditAmount,
    string? BranchId = null,
    string? DepartmentId = null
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
    string? SourceModule,
    string? SourceReference,
    int Status,
    decimal TotalDebit,
    decimal TotalCredit,
    DateTime? ApprovedAt,
    DateTime? PostedAt,
    string? ReversalOfEntryId,
    string? ReversedByEntryId,
    string? ReversalReason,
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
    string? SourceModule,
    string? SourceReference,
    int Status,
    decimal TotalDebit,
    decimal TotalCredit,
    DateTime? ApprovedAt,
    string? ApprovedBy,
    DateTime? PostedAt,
    string? PostedBy,
    string? ReversalOfEntryId,
    string? ReversedByEntryId,
    string? ReversalReason,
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
    IReadOnlyList<JournalEntryLineRequest> Lines,
    string? SourceModule = null,
    string? SourceReference = null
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
    long RowVersion = 0,
    string? SourceModule = null,
    string? SourceReference = null
);

/// <summary>Optional optimistic concurrency / idempotency payload for approving or posting a journal entry.</summary>
public sealed record PostJournalEntryRequest(long? RowVersion = null, string? IdempotencyKey = null);

/// <summary>Payload required to reverse a posted journal entry.</summary>
public sealed record ReverseJournalEntryRequest(
    string Reason,
    string? ReversalPeriodId = null,
    DateOnly? ReversalDate = null,
    long? RowVersion = null
);
