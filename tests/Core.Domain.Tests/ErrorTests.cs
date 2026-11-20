using AstraFlow.Assertions;
using Core.Application.Common;

namespace Core.Domain.Tests;

/// <summary>
/// Tests for the Error record and its factory methods.
/// </summary>
public class ErrorTests
{
    [Fact]
    public void None_ShouldHaveEmptyCodeAndMessage()
    {
        Error.None.Code.Should().BeEmpty();
        Error.None.Message.Should().BeEmpty();
    }

    [Fact]
    public void NullValue_ShouldBeValidationError()
    {
        Error.NullValue.Code.Should().Be("Error.NullValue");
        Error.NullValue.Type.Should().Be(ErrorType.Validation);
    }

    // ──────────────────────────────────────────────
    // Localized error factories (code + message)
    // ──────────────────────────────────────────────

    [Fact]
    public void NotFound_WithCodeAndMessage_ShouldSetCorrectType()
    {
        var error = Error.NotFound("ADMIN_NOT_FOUND", "Admin not found");

        error.Code.Should().Be("ADMIN_NOT_FOUND");
        error.Message.Should().Be("Admin not found");
        error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public void Conflict_WithCodeAndMessage_ShouldSetCorrectType()
    {
        var error = Error.Conflict("DUPLICATE_EMAIL", "Email already exists");

        error.Code.Should().Be("DUPLICATE_EMAIL");
        error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public void Validation_WithCodeAndMessage_ShouldSetCorrectType()
    {
        var error = Error.Validation("INVALID_INPUT", "Input is invalid");

        error.Code.Should().Be("INVALID_INPUT");
        error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public void Unauthorized_WithCodeAndMessage_ShouldSetCorrectType()
    {
        var error = Error.Unauthorized("NO_TOKEN", "No token provided");

        error.Code.Should().Be("NO_TOKEN");
        error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public void Forbidden_WithCodeAndMessage_ShouldSetCorrectType()
    {
        var error = Error.Forbidden("INSUFFICIENT_PERMISSION", "Access denied");

        error.Code.Should().Be("INSUFFICIENT_PERMISSION");
        error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public void Problem_WithCodeAndMessage_ShouldBeFailureType()
    {
        var error = Error.Problem("INTERNAL_ERROR", "Something went wrong");

        error.Code.Should().Be("INTERNAL_ERROR");
        error.Type.Should().Be(ErrorType.Failure);
    }

    // ──────────────────────────────────────────────
    // Legacy factories (message-only)
    // ──────────────────────────────────────────────

    [Fact]
    public void NotFound_EntityWithId_ShouldFormatMessage()
    {
        var id = Guid.NewGuid();
        var error = Error.NotFound("Admin", id);

        error.Code.Should().Be("Admin.NotFound");
        error.Message.Should().Contain(id.ToString());
        error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public void LegacyValidation_ShouldUseGenericCode()
    {
        var error = Error.Validation("Invalid email format");

        error.Code.Should().Be("Error.Validation");
        error.Type.Should().Be(ErrorType.Validation);
    }

    // ──────────────────────────────────────────────
    // Record equality
    // ──────────────────────────────────────────────

    [Fact]
    public void TwoErrors_SameValues_ShouldBeEqual()
    {
        var error1 = Error.Validation("CODE", "Message");
        var error2 = Error.Validation("CODE", "Message");

        error1.Should().Be(error2);
    }

    [Fact]
    public void TwoErrors_DifferentCodes_ShouldNotBeEqual()
    {
        var error1 = Error.Validation("CODE_A", "Message");
        var error2 = Error.Validation("CODE_B", "Message");

        error1.Should().NotBe(error2);
    }
}
