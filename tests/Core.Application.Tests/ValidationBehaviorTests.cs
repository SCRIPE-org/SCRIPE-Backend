using Core.Application.Behaviors;
using Core.Application.Common;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using NSubstitute;
using TestCommon.Helpers;

namespace Core.Application.Tests;

/// <summary>
/// Tests for the ValidationBehavior pipeline.
/// </summary>
public class ValidationBehaviorTests
{
    // ──────────────────────────────────────────────
    // Test command and validator
    // ──────────────────────────────────────────────

    public record TestCommand(string Name, string Email) : IRequest<Result<Guid>>;

    private class TestCommandValidator : AbstractValidator<TestCommand>
    {
        public TestCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");
            RuleFor(x => x.Email).NotEmpty().EmailAddress().WithMessage("Valid email is required");
        }
    }

    // ──────────────────────────────────────────────
    // No validators registered
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_NoValidators_ShouldCallNext()
    {
        var behavior = new ValidationBehavior<TestCommand, Result<Guid>>(
            Enumerable.Empty<IValidator<TestCommand>>()
        );

        var expectedId = Guid.NewGuid();
        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();
        next().Returns(Result.Success(expectedId));

        var result = await behavior.Handle(
            new TestCommand("Test", "test@email.com"),
            next,
            CancellationToken.None
        );

        result.ShouldBeSuccess().Should().Be(expectedId);
        await next.Received(1)();
    }

    // ──────────────────────────────────────────────
    // Valid command
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ValidCommand_ShouldCallNextAndReturnResult()
    {
        var validators = new List<IValidator<TestCommand>> { new TestCommandValidator() };
        var behavior = new ValidationBehavior<TestCommand, Result<Guid>>(validators);

        var expectedId = Guid.NewGuid();
        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();
        next().Returns(Result.Success(expectedId));

        var result = await behavior.Handle(
            new TestCommand("Valid Name", "valid@email.com"),
            next,
            CancellationToken.None
        );

        result.ShouldBeSuccess().Should().Be(expectedId);
        await next.Received(1)();
    }

    // ──────────────────────────────────────────────
    // Invalid command
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_EmptyName_ShouldReturnValidationError()
    {
        var validators = new List<IValidator<TestCommand>> { new TestCommandValidator() };
        var behavior = new ValidationBehavior<TestCommand, Result<Guid>>(validators);

        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();

        var result = await behavior.Handle(
            new TestCommand("", "valid@email.com"),
            next,
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Message.Should().Contain("Name is required");
        await next.DidNotReceive()();
    }

    [Fact]
    public async Task Handle_InvalidEmail_ShouldReturnValidationError()
    {
        var validators = new List<IValidator<TestCommand>> { new TestCommandValidator() };
        var behavior = new ValidationBehavior<TestCommand, Result<Guid>>(validators);

        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();

        var result = await behavior.Handle(
            new TestCommand("Name", "not-an-email"),
            next,
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await next.DidNotReceive()();
    }

    [Fact]
    public async Task Handle_MultipleValidationErrors_ShouldJoinMessages()
    {
        var validators = new List<IValidator<TestCommand>> { new TestCommandValidator() };
        var behavior = new ValidationBehavior<TestCommand, Result<Guid>>(validators);

        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();

        var result = await behavior.Handle(new TestCommand("", ""), next, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Contain(";"); // Multiple errors joined
        await next.DidNotReceive()();
    }

    // ──────────────────────────────────────────────
    // Non-generic Result
    // ──────────────────────────────────────────────

    private record SimpleCommand(string Name) : IRequest<Result>;

    private class SimpleCommandValidator : AbstractValidator<SimpleCommand>
    {
        public SimpleCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");
        }
    }

    [Fact]
    public async Task Handle_NonGenericResult_InvalidCommand_ShouldReturnFailure()
    {
        var validators = new List<IValidator<SimpleCommand>> { new SimpleCommandValidator() };
        var behavior = new ValidationBehavior<SimpleCommand, Result>(validators);

        var next = Substitute.For<RequestHandlerDelegate<Result>>();

        var result = await behavior.Handle(new SimpleCommand(""), next, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }
}
