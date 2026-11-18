using System;
using AstraFlow.Assertions;
using Marketplace.Domain.Services;
using Xunit;

namespace Marketplace.Application.Tests;

public sealed class CommissionMathTests
{
    [Theory]
    [InlineData(1000, 0.20, 200, 800)]
    [InlineData(1000, 0, 0, 1000)]
    [InlineData(1000, 1, 1000, 0)]
    [InlineData(99.99, 0.20, 20.00, 79.99)]
    public void Split_ShouldComputeCommissionAndNet_ThatSumBackToGross(
        decimal gross,
        decimal rate,
        decimal expectedCommission,
        decimal expectedNet
    )
    {
        var (commission, net) = CommissionMath.Split(gross, rate);

        commission.Should().Be(expectedCommission);
        net.Should().Be(expectedNet);
        (commission + net)
            .Should()
            .Be(gross, "commission and net must always reconcile back to gross exactly");
    }

    [Fact]
    public void Split_ShouldThrow_WhenGrossAmountIsNegative()
    {
        var act = () => CommissionMath.Split(-1m, 0.20m);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Split_ShouldThrow_WhenRateIsOutOfRange(decimal rate)
    {
        var act = () => CommissionMath.Split(100m, rate);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
