using AstraFlow.Assertions;
using Entitlements.Application.Services;

namespace Entitlements.Application.Tests;

/// <summary>
/// Unit tests for ConditionMatcherService.
/// Tests the concrete implementation directly — it is a pure function with no infrastructure dependencies.
/// </summary>
public sealed class ConditionMatcherServiceTests
{
    private readonly ConditionMatcherService _sut = new();

    [Fact]
    public void Matches_EmptyJson_ReturnsTrue()
    {
        // Arrange
        var answers = new Dictionary<string, IReadOnlyList<string>>();

        // Act
        var result = _sut.Matches("{}", answers);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void Matches_NullOrWhitespaceJson_ReturnsTrue()
    {
        // Arrange
        var answers = new Dictionary<string, IReadOnlyList<string>>();

        // Act
        var result = _sut.Matches("", answers);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void Matches_InvalidJson_ReturnsFalse()
    {
        // Arrange
        var answers = new Dictionary<string, IReadOnlyList<string>>();

        // Act
        var result = _sut.Matches("not-json", answers);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void Matches_SingleValueCondition_WhenAnswerMatches_ReturnsTrue()
    {
        // Arrange
        var conditionJson = """{"team": "51-200"}""";
        var answers = new Dictionary<string, IReadOnlyList<string>>
        {
            ["team"] = new List<string> { "51-200" },
        };

        // Act
        var result = _sut.Matches(conditionJson, answers);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void Matches_SingleValueCondition_WhenAnswerDoesNotMatch_ReturnsFalse()
    {
        // Arrange
        var conditionJson = """{"team": "51-200"}""";
        var answers = new Dictionary<string, IReadOnlyList<string>>
        {
            ["team"] = new List<string> { "1-10" },
        };

        // Act
        var result = _sut.Matches(conditionJson, answers);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void Matches_ArrayCondition_WhenAtLeastOneValuePresent_ReturnsTrue()
    {
        // Arrange
        var conditionJson = """{"priorities": ["compliance", "erp"]}""";
        var answers = new Dictionary<string, IReadOnlyList<string>>
        {
            ["priorities"] = new List<string> { "compliance" },
        };

        // Act
        var result = _sut.Matches(conditionJson, answers);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void Matches_ArrayCondition_WhenNoMatchingValues_ReturnsFalse()
    {
        // Arrange
        var conditionJson = """{"priorities": ["compliance", "erp"]}""";
        var answers = new Dictionary<string, IReadOnlyList<string>>
        {
            ["priorities"] = new List<string> { "accounting" },
        };

        // Act
        var result = _sut.Matches(conditionJson, answers);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void Matches_MissingKey_ReturnsFalse()
    {
        // Arrange
        var conditionJson = """{"team": "51-200"}""";
        var answers = new Dictionary<string, IReadOnlyList<string>>();

        // Act
        var result = _sut.Matches(conditionJson, answers);

        // Assert
        result.Should().BeFalse();
    }
}
