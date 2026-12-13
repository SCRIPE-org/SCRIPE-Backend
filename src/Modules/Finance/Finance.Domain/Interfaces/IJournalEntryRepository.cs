using Core.Domain.Abstractions;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>Projected posted journal line used to build dynamic general ledger and trial balance reports.</summary>
public sealed record PostedJournalLineReadModel(
    Guid JournalEntryId,
    Guid JournalLineId,
    Guid AccountingPeriodId,
    string PeriodCode,
    Guid AccountingAccountId,
    string EntryNumber,
    DateOnly EntryDate,
    DateTime? PostedAt,
    DateTime CreatedAt,
    string Description,
    string? LineDescription,
    string CurrencyCode,
    string? Reference,
    string? SourceModule,
    string? SourceReference,
    JournalEntryStatus EntryStatus,
    int LineNumber,
    Guid? BranchId,
    Guid? DepartmentId,
    decimal DebitAmount,
    decimal CreditAmount
);

/// <summary>Aggregated debit and credit totals per account prior to a reporting cutoff.</summary>
public sealed record AccountMovementTotals(Guid AccountingAccountId, decimal TotalDebit, decimal TotalCredit);

/// <summary>Repository contract for double-entry journal headers and lines.</summary>
public interface IJournalEntryRepository : IRepository<JournalEntry, Guid>
{
    /// <summary>Returns a paged list of journal entries scoped to tenant and legal entity.</summary>
    Task<(IReadOnlyList<JournalEntry> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        Guid legalEntityId,
        int page,
        int pageSize,
        string? search,
        Guid? accountingPeriodId,
        JournalEntryStatus? status,
        CancellationToken ct = default
    );

    /// <summary>Returns ordered lines belonging to a journal entry.</summary>
    Task<IReadOnlyList<JournalEntryLine>> GetLinesAsync(
        Guid tenantId,
        Guid journalEntryId,
        CancellationToken ct = default
    );

    /// <summary>Checks whether an entry number already exists for the legal entity.</summary>
    Task<bool> ExistsByNumberAsync(
        Guid tenantId,
        Guid legalEntityId,
        string entryNumber,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>Checks whether any non-deleted journal line references the specified account.</summary>
    Task<bool> HasLinesForAccountAsync(
        Guid tenantId,
        Guid accountingAccountId,
        CancellationToken ct = default
    );

    /// <summary>Checks whether any posted or reversed journal line references the specified account.</summary>
    Task<bool> HasPostedLinesForAccountAsync(
        Guid tenantId,
        Guid accountingAccountId,
        CancellationToken ct = default
    );

    /// <summary>Checks whether any journal entry references the specified period.</summary>
    Task<bool> HasEntriesForPeriodAsync(
        Guid tenantId,
        Guid accountingPeriodId,
        CancellationToken ct = default
    );

    /// <summary>Checks whether any unposted draft or pending entry remains in the period.</summary>
    Task<bool> HasUnpostedEntriesForPeriodAsync(
        Guid tenantId,
        Guid accountingPeriodId,
        CancellationToken ct = default
    );

    /// <summary>Checks whether a posted entry already exists for the specified source reference.</summary>
    Task<bool> ExistsPostedBySourceAsync(
        Guid tenantId,
        Guid legalEntityId,
        string sourceModule,
        string sourceReference,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>Adds initial journal lines tracked in the unit of work.</summary>
    Task AddLinesAsync(IEnumerable<JournalEntryLine> lines, CancellationToken ct = default);

    /// <summary>Replaces all lines for an existing draft journal entry.</summary>
    Task ReplaceLinesAsync(
        Guid tenantId,
        Guid journalEntryId,
        IReadOnlyList<JournalEntryLine> newLines,
        CancellationToken ct = default
    );

    /// <summary>Marks all lines of a draft journal entry deleted when deleting the draft header.</summary>
    Task MarkLinesDeletedAsync(Guid tenantId, Guid journalEntryId, CancellationToken ct = default);

    /// <summary>Returns aggregated posted debit/credit totals strictly before <paramref name="beforeDate"/>.</summary>
    Task<IReadOnlyList<AccountMovementTotals>> GetPostedAccountBalancesBeforeDateAsync(
        Guid tenantId,
        Guid legalEntityId,
        DateOnly beforeDate,
        Guid? accountingAccountId = null,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default
    );

    /// <summary>Returns aggregated posted debit/credit totals per account within an inclusive date window.</summary>
    Task<IReadOnlyList<AccountMovementTotals>> GetPostedPeriodAccountTotalsAsync(
        Guid tenantId,
        Guid legalEntityId,
        DateOnly? fromDate,
        DateOnly? toDate,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default
    );

    /// <summary>Returns chronologically ordered posted/reversed journal lines for ledger and trial balance projections.</summary>
    Task<IReadOnlyList<PostedJournalLineReadModel>> GetPostedLedgerLinesAsync(
        Guid tenantId,
        Guid legalEntityId,
        Guid? accountingAccountId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default
    );
}
