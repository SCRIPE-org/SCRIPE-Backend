using Finance.Domain.Accounting;

namespace Finance.Application.Tests.Accounting;

public class JournalBalanceValidatorTests
{
    [Fact]
    public void BalancedEntry_IsAccepted() =>
        Assert.Equal(JournalBalanceError.None, JournalBalanceValidator.Validate([
            new(100m, 0m), new(0m, 40m), new(0m, 60m),
        ]));

    [Fact]
    public void UnbalancedEntry_IsRejectedWithoutRounding() =>
        Assert.Equal(JournalBalanceError.Unbalanced, JournalBalanceValidator.Validate([
            new(100m, 0m), new(0m, 99.999m),
        ]));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, 1)]
    public void InvalidLine_IsRejected(int debit, int credit) =>
        Assert.Equal(JournalBalanceError.InvalidLine, JournalBalanceValidator.Validate([
            new(debit, credit), new(0m, 1m),
        ]));

    [Fact]
    public void SingleLine_IsRejected() =>
        Assert.Equal(JournalBalanceError.InsufficientLines, JournalBalanceValidator.Validate([new(1m, 0m)]));

    [Fact]
    public void Overflow_IsRejected() =>
        Assert.Equal(JournalBalanceError.AmountOverflow, JournalBalanceValidator.Validate([
            new(decimal.MaxValue, 0m), new(1m, 0m), new(0m, 1m),
        ]));
}
