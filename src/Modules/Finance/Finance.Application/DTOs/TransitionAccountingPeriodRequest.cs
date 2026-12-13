namespace Finance.Application.DTOs;

/// <summary>Optional optimistic concurrency payload when transitioning accounting period state.</summary>
public sealed record TransitionAccountingPeriodRequest(long? RowVersion = null);
