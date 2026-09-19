
using Core.Application.Common;
using AwesomeAssertions;

namespace TestCommon.Helpers;

/// <summary>
/// Extension methods for asserting Result pattern outcomes in tests.
/// Usage: result.ShouldBeSuccess(); result.ShouldBeFailure("ERROR_CODE");
/// </summary>
public static class ResultAssertions
{
    /// <summary>
    /// Asserts that the result is successful.
    /// </summary>
    public static void ShouldBeSuccess(this Result result)
    {
        result
            .IsSuccess.Should()
            .BeTrue(
                $"Expected Success but got Failure with Error: [{result.Error.Code}] {result.Error.Message}"
            );
    }

    /// <summary>
    /// Asserts that the result is successful and returns the value.
    /// </summary>
    public static TValue ShouldBeSuccess<TValue>(this Result<TValue> result)
    {
        result
            .IsSuccess.Should()
            .BeTrue(
                $"Expected Success but got Failure with Error: [{result.Error.Code}] {result.Error.Message}"
            );
        return result.Value;
    }

    /// <summary>
    /// Asserts that the result is a failure.
    /// </summary>
    public static Error ShouldBeFailure(this Result result)
    {
        result.IsFailure.Should().BeTrue("Expected Failure but got Success");
        return result.Error;
    }

    /// <summary>
    /// Asserts that the result is a failure with a specific error code.
    /// </summary>
    public static Error ShouldBeFailure(this Result result, string expectedCode)
    {
        result.IsFailure.Should().BeTrue("Expected Failure but got Success");
        result
            .Error.Code.Should()
            .Be(
                expectedCode,
                $"Expected error code '{expectedCode}' but got '{result.Error.Code}'"
            );
        return result.Error;
    }

    /// <summary>
    /// Asserts that the result is a failure with a specific error type.
    /// </summary>
    public static Error ShouldBeFailure(this Result result, ErrorType expectedType)
    {
        result.IsFailure.Should().BeTrue("Expected Failure but got Success");
        result
            .Error.Type.Should()
            .Be(
                expectedType,
                $"Expected error type '{expectedType}' but got '{result.Error.Type}'"
            );
        return result.Error;
    }

    /// <summary>
    /// Asserts that the result is a failure with a specific error code (generic version).
    /// </summary>
    public static Error ShouldBeFailure<TValue>(this Result<TValue> result, string expectedCode)
    {
        result.IsFailure.Should().BeTrue("Expected Failure but got Success");
        result
            .Error.Code.Should()
            .Be(
                expectedCode,
                $"Expected error code '{expectedCode}' but got '{result.Error.Code}'"
            );
        return result.Error;
    }
}
