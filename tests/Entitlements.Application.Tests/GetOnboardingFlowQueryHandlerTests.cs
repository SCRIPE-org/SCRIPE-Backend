using AstraFlow.Assertions;
using Core.Application.Common;
using Entitlements.Application.Queries.Onboarding.GetOnboardingFlow;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Tests for GetOnboardingFlowQueryHandler — verifies the in-memory projection of the
/// already-included entity graph into the flow DTO, focusing on the option-level
/// conditions + RelevanceBoost added for the signup Intelligence Engine (task B3).
/// </summary>
public class GetOnboardingFlowQueryHandlerTests
{
    private readonly IOnboardingQuestionRepository _repo =
        Substitute.For<IOnboardingQuestionRepository>();
    private readonly GetOnboardingFlowQueryHandler _sut;

    public GetOnboardingFlowQueryHandlerTests()
    {
        _sut = new GetOnboardingFlowQueryHandler(_repo);
    }

    [Fact]
    public async Task Handle_OptionWithConditionAndBoost_ProjectsConditionsAndRelevanceBoost()
    {
        // Arrange — an option carrying a RelevanceBoost and one visibility condition
        var option = new OnboardingAnswerOption
        {
            Id = Guid.NewGuid(),
            Value = "compliance",
            LabelEn = "Compliance",
            LabelAr = "الامتثال",
            SortOrder = 0,
            RelevanceBoost = 5,
            Conditions = new List<OnboardingAnswerOptionCondition>
            {
                new()
                {
                    DependsOnQuestionKey = "scale_healthcare",
                    MatchValues = new[] { "hospital", "clinic" },
                    MatchMode = ConditionMatchMode.AnyOf,
                },
            },
        };

        var question = new OnboardingQuestion
        {
            Id = Guid.NewGuid(),
            Key = "priorities",
            QuestionType = QuestionType.MultiSelect,
            MinSelections = 1,
            MaxSelections = 3,
            IsRequired = true,
            SortOrder = 0,
            LabelEn = "What matters most?",
            LabelAr = "ما الأهم؟",
            Options = new List<OnboardingAnswerOption> { option },
        };

        _repo
            .GetFlowAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new List<OnboardingQuestion> { question });

        // Act
        var result = await _sut.Handle(new GetOnboardingFlowQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var dto = result.Value.Questions.Single().Options.Single();
        dto.RelevanceBoost.Should().Be(5);
        dto.Conditions.Should().HaveCount(1);

        var condition = dto.Conditions.Single();
        condition.DependsOnQuestionKey.Should().Be("scale_healthcare");
        condition.MatchValues.Should().BeEquivalentTo("hospital", "clinic");
        // MatchMode is serialized as the enum's string name to match the frontend contract.
        condition.MatchMode.Should().Be("AnyOf");
    }

    [Fact]
    public async Task Handle_OptionWithoutConditions_ReturnsEmptyConditionsAndZeroBoost()
    {
        // Arrange — a plain option with no conditions and the default boost
        var option = new OnboardingAnswerOption
        {
            Id = Guid.NewGuid(),
            Value = "solo",
            LabelEn = "Just me",
            LabelAr = "أنا فقط",
            SortOrder = 0,
        };

        var question = new OnboardingQuestion
        {
            Id = Guid.NewGuid(),
            Key = "team_size",
            LabelEn = "Team size",
            LabelAr = "حجم الفريق",
            Options = new List<OnboardingAnswerOption> { option },
        };

        _repo
            .GetFlowAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new List<OnboardingQuestion> { question });

        // Act
        var result = await _sut.Handle(new GetOnboardingFlowQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var dto = result.Value.Questions.Single().Options.Single();
        dto.RelevanceBoost.Should().Be(0);
        dto.Conditions.Should().BeEmpty();
    }
}
