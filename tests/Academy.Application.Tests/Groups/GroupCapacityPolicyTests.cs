using Academy.Domain.Policies;
using AstraFlow.Assertions;
using Xunit;

namespace Academy.Application.Tests.Groups;

public class GroupCapacityPolicyTests
{
    [Theory]
    [InlineData(0, 20, GroupCapacityStatus.Active)] // 0%
    [InlineData(10, 20, GroupCapacityStatus.Active)] // 50%
    [InlineData(17, 20, GroupCapacityStatus.Active)] // 85%
    [InlineData(21, 24, GroupCapacityStatus.Active)] // 87.5% -> 88%
    [InlineData(89, 100, GroupCapacityStatus.Active)] // 89%
    public void CapacityStatus_Below90Percent_ReturnsActive(
        int active,
        int max,
        GroupCapacityStatus expected
    )
    {
        var status = GroupCapacityPolicy.GetCapacityStatus(active, max);
        status.Should().Be(expected);
        GroupCapacityPolicy.IsNearFull(active, max).Should().BeFalse();
        GroupCapacityPolicy.IsFull(active, max).Should().BeFalse();
    }

    [Theory]
    [InlineData(18, 20, GroupCapacityStatus.NearFull)] // 90%
    [InlineData(19, 20, GroupCapacityStatus.NearFull)] // 95%
    [InlineData(22, 24, GroupCapacityStatus.NearFull)] // 91.67% -> 92%
    [InlineData(9, 10, GroupCapacityStatus.NearFull)] // 90%
    [InlineData(99, 100, GroupCapacityStatus.NearFull)] // 99%
    public void CapacityStatus_Between90And99Percent_ReturnsNearFull(
        int active,
        int max,
        GroupCapacityStatus expected
    )
    {
        var status = GroupCapacityPolicy.GetCapacityStatus(active, max);
        status.Should().Be(expected);
        GroupCapacityPolicy.IsNearFull(active, max).Should().BeTrue();
        GroupCapacityPolicy.IsFull(active, max).Should().BeFalse();
    }

    [Theory]
    [InlineData(20, 20, GroupCapacityStatus.Full)] // 100%
    [InlineData(24, 24, GroupCapacityStatus.Full)] // 100%
    [InlineData(10, 10, GroupCapacityStatus.Full)] // 100%
    [InlineData(25, 24, GroupCapacityStatus.Full)] // > 100%
    public void CapacityStatus_AtOrAbove100Percent_ReturnsFull(
        int active,
        int max,
        GroupCapacityStatus expected
    )
    {
        var status = GroupCapacityPolicy.GetCapacityStatus(active, max);
        status.Should().Be(expected);
        GroupCapacityPolicy.IsNearFull(active, max).Should().BeFalse();
        GroupCapacityPolicy.IsFull(active, max).Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 0, GroupCapacityStatus.Active)]
    [InlineData(5, 0, GroupCapacityStatus.Active)]
    [InlineData(0, -1, GroupCapacityStatus.Active)]
    public void CapacityStatus_ZeroOrNegativeCapacity_ReturnsActive(
        int active,
        int max,
        GroupCapacityStatus expected
    )
    {
        var status = GroupCapacityPolicy.GetCapacityStatus(active, max);
        status.Should().Be(expected);
        GroupCapacityPolicy.IsFull(active, max).Should().BeFalse();
    }
}
