namespace Venue.Domain.Interfaces;

/// <summary>
/// Bounded operations-calendar result page where truncation is explicit so callers never mistake a partial window for completeness.
/// </summary>
/// <param name="Items">Bounded list of operations-calendar allocations.</param>
/// <param name="IsTruncated">True when additional allocations matched beyond the requested maximum.</param>
public sealed record OperationsCalendarAllocationPage(
    IReadOnlyList<OperationsCalendarAllocation> Items,
    bool IsTruncated
);
