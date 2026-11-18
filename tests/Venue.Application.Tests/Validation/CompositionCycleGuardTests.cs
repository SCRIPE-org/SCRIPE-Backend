using AstraFlow.Assertions;
using Venue.Application.Validation;

namespace Venue.Application.Tests.Validation;

public sealed class CompositionCycleGuardTests
{
    [Fact]
    public void WouldCreateCycle_WhenProposedParentIsTheResourceItself()
    {
        var resourceId = Guid.NewGuid();

        var result = CompositionCycleGuard.WouldCreateCycle(
            resourceId,
            resourceId,
            Array.Empty<Guid>()
        );

        result.Should().BeTrue();
    }

    [Fact]
    public void WouldCreateCycle_WhenProposedParentsAncestorChainContainsTheResource()
    {
        // resource -> A -> B -> resource would be a cycle: B's ancestor chain already contains
        // "resource" (grandparent), so making B the parent of "resource" closes the loop.
        var resourceId = Guid.NewGuid();
        var parentB = Guid.NewGuid();
        var ancestorsOfB = new[] { Guid.NewGuid(), resourceId };

        var result = CompositionCycleGuard.WouldCreateCycle(resourceId, parentB, ancestorsOfB);

        result.Should().BeTrue();
    }

    [Fact]
    public void DoesNotCreateCycle_WhenProposedParentIsUnrelated()
    {
        var resourceId = Guid.NewGuid();
        var unrelatedParent = Guid.NewGuid();
        var ancestorsOfUnrelatedParent = new[] { Guid.NewGuid(), Guid.NewGuid() };

        var result = CompositionCycleGuard.WouldCreateCycle(
            resourceId,
            unrelatedParent,
            ancestorsOfUnrelatedParent
        );

        result.Should().BeFalse();
    }

    [Fact]
    public void DoesNotCreateCycle_WhenProposedParentHasNoAncestors()
    {
        var resourceId = Guid.NewGuid();
        var rootParent = Guid.NewGuid();

        var result = CompositionCycleGuard.WouldCreateCycle(
            resourceId,
            rootParent,
            Array.Empty<Guid>()
        );

        result.Should().BeFalse();
    }
}
