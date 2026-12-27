using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Xunit;

namespace CRM.Application.Tests;

public class CrmPipelineStageTests
{
    [Fact]
    public void DefaultStages_ShouldContainExactlyFiveActiveStagesInContiguousOrder()
    {
        // Assert: 5 active stages, no terminal outcomes in stage catalog
        DefaultStageKeys.All.Should().HaveCount(5);
        DefaultStageKeys
            .All.Should()
            .ContainInOrder(
                DefaultStageKeys.Discovery,
                DefaultStageKeys.Qualification,
                DefaultStageKeys.SolutionFit,
                DefaultStageKeys.Proposal,
                DefaultStageKeys.Negotiation
            );
    }

    [Theory]
    [InlineData(10, 40, false)] // Discovery < Proposal
    [InlineData(20, 40, false)] // Qualification < Proposal
    [InlineData(30, 40, false)] // SolutionFit < Proposal
    [InlineData(40, 40, true)] // Proposal >= Proposal (Contact Required!)
    [InlineData(50, 40, true)] // Negotiation >= Proposal (Contact Required!)
    public void RequiresVerifiedContact_ShouldFollowServerAuthoritativeSortOrderRule(
        int stageSortOrder,
        int proposalStageSortOrder,
        bool expectedRequiresContact
    )
    {
        // Arrange
        var stage = new CrmPipelineStage
        {
            StageKey = "test.stage",
            SortOrder = stageSortOrder,
            LabelEn = "Test Stage",
        };

        // Act
        var requiresContact = stage.RequiresVerifiedContact(proposalStageSortOrder);

        // Assert: Verified contact is required when entering Proposal or a stage ordered at or after Proposal
        if (expectedRequiresContact)
        {
            requiresContact.Should().BeTrue();
        }
        else
        {
            requiresContact.Should().BeFalse();
        }
    }

    [Fact]
    public void CrmPipelineStage_ShouldHaveZeroRetirementFields()
    {
        // Assert via reflection: CrmPipelineStage must not declare any retirement flags/fields
        var propertyNames = typeof(CrmPipelineStage).GetProperties().Select(p => p.Name).ToList();

        propertyNames
            .Should()
            .NotContain(p => p.Contains("Retired", StringComparison.OrdinalIgnoreCase));
        propertyNames
            .Should()
            .NotContain(p => p.Contains("Retirement", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(25)]
    [InlineData(100)]
    public void ProbabilityPercent_WithValidValue_ShouldSetCorrectly(int validProbability)
    {
        var stage = new CrmPipelineStage
        {
            StageKey = "test.stage",
            LabelEn = "Test Stage",
            ProbabilityPercent = validProbability,
        };

        stage.ProbabilityPercent.Should().Be(validProbability);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-50)]
    [InlineData(101)]
    [InlineData(200)]
    public void ProbabilityPercent_WithOutOfRangeValue_ShouldThrowArgumentOutOfRangeException(
        int invalidProbability
    )
    {
        var stage = new CrmPipelineStage { StageKey = "test.stage", LabelEn = "Test Stage" };

        var act = () => stage.ProbabilityPercent = invalidProbability;

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ProbabilityPercent_DefaultValue_ShouldBeNullPerC1Policy()
    {
        var stage = new CrmPipelineStage { StageKey = "default.discovery", LabelEn = "Discovery" };

        stage.ProbabilityPercent.Should().BeNull();
    }
}
