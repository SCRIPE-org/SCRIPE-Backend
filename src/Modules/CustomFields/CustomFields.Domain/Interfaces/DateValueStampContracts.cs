namespace CustomFields.Domain.Interfaces;

/// <summary>
/// Input item for conditionally stamping <c>ValueDateOnly</c> from a previously read <c>ValueDate</c>
/// row without overwriting concurrent tenant Date edits.
/// </summary>
public sealed record DateValueStampCandidate(
    Guid RowId,
    Guid? TenantId,
    DateTime ExpectedValueDateUtc,
    DateOnly NewValueDateOnly
);

/// <summary>
/// Outcome of one conditional <c>ValueDateOnly</c> batch update pass.
/// </summary>
public sealed record DateValueStampBatchResult(
    int MovedCount,
    IReadOnlyList<Guid> StaleOrSkippedIds
);
