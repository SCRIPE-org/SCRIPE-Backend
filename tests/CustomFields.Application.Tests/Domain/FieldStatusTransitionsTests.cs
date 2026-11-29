using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.Domain;

/// <summary>
/// Exhaustive matrix coverage for FieldStatusTransitions.CanTransition (Wave 1
/// Closure Batch 1 Task 3) -- the forward-only, monotonic-by-ordinal rule
/// documented on FieldDefinitionStatus and shared (per ruling R1) by
/// FieldVersionStatus. Both enums are Draft(0) -> Published(1) ->
/// Deprecated(2) -> Archived(3), so the rule is `to >= from`: forward
/// (including skipping) is allowed, same-state is allowed as an idempotent
/// no-op (ruling R2), backward is never allowed.
///
/// Each enum's full 4x4 = 16 cells is written out as an independent literal
/// per ruling's instruction: a test that re-derives `to >= from` from
/// Enum.GetValues would pass even if the implementation's formula were wrong.
/// </summary>
public sealed class FieldStatusTransitionsTests
{
    // Every (from, to) pair for FieldDefinitionStatus: 4 x 4 = 16 cells.
    [Theory]
    [InlineData(FieldDefinitionStatus.Draft, FieldDefinitionStatus.Draft, true)]
    [InlineData(FieldDefinitionStatus.Draft, FieldDefinitionStatus.Published, true)]
    [InlineData(FieldDefinitionStatus.Draft, FieldDefinitionStatus.Deprecated, true)]
    [InlineData(FieldDefinitionStatus.Draft, FieldDefinitionStatus.Archived, true)]
    [InlineData(FieldDefinitionStatus.Published, FieldDefinitionStatus.Draft, false)]
    [InlineData(FieldDefinitionStatus.Published, FieldDefinitionStatus.Published, true)]
    [InlineData(FieldDefinitionStatus.Published, FieldDefinitionStatus.Deprecated, true)]
    [InlineData(FieldDefinitionStatus.Published, FieldDefinitionStatus.Archived, true)]
    [InlineData(FieldDefinitionStatus.Deprecated, FieldDefinitionStatus.Draft, false)]
    [InlineData(FieldDefinitionStatus.Deprecated, FieldDefinitionStatus.Published, false)]
    [InlineData(FieldDefinitionStatus.Deprecated, FieldDefinitionStatus.Deprecated, true)]
    [InlineData(FieldDefinitionStatus.Deprecated, FieldDefinitionStatus.Archived, true)]
    [InlineData(FieldDefinitionStatus.Archived, FieldDefinitionStatus.Draft, false)]
    [InlineData(FieldDefinitionStatus.Archived, FieldDefinitionStatus.Published, false)]
    [InlineData(FieldDefinitionStatus.Archived, FieldDefinitionStatus.Deprecated, false)]
    [InlineData(FieldDefinitionStatus.Archived, FieldDefinitionStatus.Archived, true)]
    public void DefinitionTransition_MatchesTheForwardOnlyRule(
        FieldDefinitionStatus from,
        FieldDefinitionStatus to,
        bool expected
    ) => FieldStatusTransitions.CanTransition(from, to).Should().Be(expected);

    // Identical 16-cell matrix for FieldVersionStatus, written out independently
    // (not derived from the FieldDefinitionStatus matrix or from the
    // implementation's own formula).
    [Theory]
    [InlineData(FieldVersionStatus.Draft, FieldVersionStatus.Draft, true)]
    [InlineData(FieldVersionStatus.Draft, FieldVersionStatus.Published, true)]
    [InlineData(FieldVersionStatus.Draft, FieldVersionStatus.Deprecated, true)]
    [InlineData(FieldVersionStatus.Draft, FieldVersionStatus.Archived, true)]
    [InlineData(FieldVersionStatus.Published, FieldVersionStatus.Draft, false)]
    [InlineData(FieldVersionStatus.Published, FieldVersionStatus.Published, true)]
    [InlineData(FieldVersionStatus.Published, FieldVersionStatus.Deprecated, true)]
    [InlineData(FieldVersionStatus.Published, FieldVersionStatus.Archived, true)]
    [InlineData(FieldVersionStatus.Deprecated, FieldVersionStatus.Draft, false)]
    [InlineData(FieldVersionStatus.Deprecated, FieldVersionStatus.Published, false)]
    [InlineData(FieldVersionStatus.Deprecated, FieldVersionStatus.Deprecated, true)]
    [InlineData(FieldVersionStatus.Deprecated, FieldVersionStatus.Archived, true)]
    [InlineData(FieldVersionStatus.Archived, FieldVersionStatus.Draft, false)]
    [InlineData(FieldVersionStatus.Archived, FieldVersionStatus.Published, false)]
    [InlineData(FieldVersionStatus.Archived, FieldVersionStatus.Deprecated, false)]
    [InlineData(FieldVersionStatus.Archived, FieldVersionStatus.Archived, true)]
    public void VersionTransition_MatchesTheForwardOnlyRule(
        FieldVersionStatus from,
        FieldVersionStatus to,
        bool expected
    ) => FieldStatusTransitions.CanTransition(from, to).Should().Be(expected);

    [Fact]
    public void BothEnums_StillHaveExactlyFourMembers_SoTheMatrixIsExhaustive()
    {
        Enum.GetValues<FieldDefinitionStatus>().Length.Should().Be(4);
        Enum.GetValues<FieldVersionStatus>().Length.Should().Be(4);
    }
}
