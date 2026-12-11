namespace Core.Application.Documents;

/// <summary>
/// Named subtotal, tax, allowance, deduction, or net-payable breakdown row on a transactional document.
/// </summary>
public sealed record TransactionalBreakdownLine(
    string Label,
    decimal Amount,
    bool IsHighlight = false
);
