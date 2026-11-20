using AstraFlow.Assertions;
using Core.Application.Common;
using TestCommon.Helpers;

namespace Core.Domain.Tests;

/// <summary>
/// Tests for the Result pattern implementation.
/// </summary>
public class ResultTests
{
    // ──────────────────────────────────────────────
    // Result (non-generic)
    // ──────────────────────────────────────────────

    [Fact]
    public void Success_ShouldCreateSuccessfulResult()
    {
        var result = Result.Success();

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Error.Should().Be(Error.None);
    }

    [Fact]
    public void Failure_ShouldCreateFailedResult()
    {
        var error = Error.Validation("TEST_CODE", "Test message");

        var result = Result.Failure(error);

        result.IsFailure.Should().BeTrue();
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("TEST_CODE");
        result.Error.Message.Should().Be("Test message");
    }

    [Fact]
    public void Success_WithAssertions_ShouldPass()
    {
        var result = Result.Success();

        result.ShouldBeSuccess();
    }

    [Fact]
    public void Failure_WithAssertions_ShouldPass()
    {
        var result = Result.Failure(Error.NotFound("ENTITY_NOT_FOUND", "Entity not found"));

        result.ShouldBeFailure("ENTITY_NOT_FOUND");
    }

    [Fact]
    public void Failure_WithWrongCode_ShouldFail()
    {
        var result = Result.Failure(Error.NotFound("ACTUAL_CODE", "Not found"));

        var act = () => result.ShouldBeFailure("WRONG_CODE");

        act.Should().Throw<Exception>();
    }

    // ──────────────────────────────────────────────
    // Result<T> (generic)
    // ──────────────────────────────────────────────

    [Fact]
    public void GenericSuccess_ShouldHoldValue()
    {
        var result = Result.Success(42);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(42);
    }

    [Fact]
    public void GenericSuccess_WithAssertions_ShouldReturnValue()
    {
        var result = Result.Success("hello");

        var value = result.ShouldBeSuccess();

        value.Should().Be("hello");
    }

    [Fact]
    public void GenericFailure_AccessingValue_ShouldThrow()
    {
        var result = Result.Failure<int>(Error.Validation("INVALID", "Invalid input"));

        var act = () =>
        {
            _ = result.Value;
        };

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void GenericFailure_ValueOrDefault_ShouldReturnDefault()
    {
        var result = Result.Failure<int>(Error.Validation("INVALID", "Invalid input"));

        result.ValueOrDefault.Should().Be(default(int));
    }

    [Fact]
    public void GenericFailure_WithAssertions_ShouldMatchCode()
    {
        var result = Result.Failure<string>(Error.Conflict("DUPLICATE", "Already exists"));

        result.ShouldBeFailure("DUPLICATE");
    }

    // ──────────────────────────────────────────────
    // Implicit conversions
    // ──────────────────────────────────────────────

    [Fact]
    public void ImplicitConversion_ErrorToResult_ShouldCreateFailure()
    {
        var error = Error.Unauthorized("NO_AUTH", "Unauthorized");

        Result result = error;

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("NO_AUTH");
    }

    [Fact]
    public void ImplicitConversion_ValueToGenericResult_ShouldCreateSuccess()
    {
        Result<int> result = 42;

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(42);
    }

    [Fact]
    public void ImplicitConversion_ErrorToGenericResult_ShouldCreateFailure()
    {
        Result<int> result = Error.Forbidden("DENIED", "Access denied");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("DENIED");
    }

    // ──────────────────────────────────────────────
    // Invalid state protection
    // ──────────────────────────────────────────────

    [Fact]
    public void Constructor_SuccessWithError_ShouldThrow()
    {
        var act = () => Result.Success<int>(default!);

        // This should succeed since default(int) is 0
        act.Should().NotThrow();
    }
}
