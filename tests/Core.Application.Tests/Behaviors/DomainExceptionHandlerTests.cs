using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Tests.Behaviors;

/// <summary>
/// End-to-end coverage for <see cref="DomainExceptionHandler{TRequest,TResponse,TException}"/>
/// through the REAL AstraFlow mediator pipeline (a real <see cref="ServiceCollection"/> and a real
/// <see cref="ISender.Send"/> dispatch, not a direct/mocked handler call) — this is what proves the
/// handler is actually wired into request dispatch and genuinely converts the exceptions it claims
/// to handle into typed <see cref="Result"/> failures instead of silently letting them propagate.
///
/// Regression coverage for the two defects fixed together:
/// <list type="number">
///   <item>
///   <c>TryCreateFailureResult</c> used to reflect for a non-existent
///   <c>Result&lt;T&gt;.Fail(string)</c> method, so the lookup always failed and the handler never
///   actually did anything (<c>SetHandled</c> was never called) even though <c>Handle()</c> ran and
///   logged a warning — i.e. it was dead code that looked alive.
///   </item>
///   <item>
///   The class used to be constrained to <c>where TRequest : IQuery&lt;TResponse&gt;</c>, so it
///   structurally could never apply to <see cref="ICommand"/>/<see cref="ICommand{TResult}"/>
///   requests (which implement <c>IRequest&lt;Result&gt;</c>/<c>IRequest&lt;Result&lt;T&gt;&gt;</c>,
///   never <c>IQuery&lt;...&gt;</c>) — i.e. it could never fire for the dominant case (commands),
///   only for queries that separately opted into wrapping their response in <c>Result&lt;T&gt;</c>.
///   </item>
/// </list>
/// </summary>
public sealed class DomainExceptionHandlerTests
{
    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAstraFlowMediator(typeof(DomainExceptionHandlerTests));
        services.AddScoped(
            typeof(IRequestExceptionHandler<,,>),
            typeof(DomainExceptionHandler<,,>)
        );
        return services.BuildServiceProvider();
    }

    // ── ICommand<TResult> — Result<T> response ──────────────────────────────────

    [Fact]
    public async Task Send_CommandWithValueThrowingKeyNotFound_ReturnsNotFoundFailure_NotThrow()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new ThrowingValueCommand(nameof(KeyNotFoundException)));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Send_CommandWithValueThrowingInvalidOperation_ReturnsConflictFailure_NotThrow()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new ThrowingValueCommand(nameof(InvalidOperationException)));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
    }

    [Fact]
    public async Task Send_CommandWithValueThrowingEfConcurrency_ReturnsRetryableConflict_NotThrow()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(
            new ThrowingValueCommand(nameof(DbUpdateConcurrencyException))
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
    }

    [Fact]
    public async Task Send_CommandWithValueThrowingUnauthorizedAccess_ReturnsForbiddenFailure_NotThrow()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(
            new ThrowingValueCommand(nameof(UnauthorizedAccessException))
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Send_CommandWithValueThrowingArgumentException_ReturnsValidationFailure_NotThrow()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new ThrowingValueCommand(nameof(ArgumentException)));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
    }

    // ── ICommand (void) — plain Result response ─────────────────────────────────

    [Fact]
    public async Task Send_VoidCommandThrowingKeyNotFound_ReturnsNotFoundFailure_NotThrow()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new ThrowingVoidCommand(nameof(KeyNotFoundException)));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    // ── IQuery<Result<T>> — queries that opt into Result<T> still work too ──────

    [Fact]
    public async Task Send_QueryReturningResultThrowingKeyNotFound_ReturnsNotFoundFailure_NotThrow()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new ThrowingResultQuery(nameof(KeyNotFoundException)));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    // ── Safety net: unmapped exceptions still propagate uncaught ────────────────

    [Fact]
    public async Task Send_CommandThrowingUnmappedException_StillPropagates()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var act = () => sender.Send(new ThrowingValueCommand(nameof(NotSupportedException)));

        await act.Should().ThrowAsync<NotSupportedException>();
    }

    // ── Safety net: non-Result responses are left completely untouched ─────────

    [Fact]
    public async Task Send_QueryReturningNonResultThrowingKeyNotFound_StillPropagates()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var act = () => sender.Send(new ThrowingRawQuery());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    // ── Test request/handler fixtures ───────────────────────────────────────────

    public sealed record ThrowingValueCommand(string ExceptionName) : ICommand<string>;

    public sealed class ThrowingValueCommandHandler
        : IRequestHandler<ThrowingValueCommand, Result<string>>
    {
        public async Task<Result<string>> Handle(
            ThrowingValueCommand request,
            CancellationToken cancellationToken
        )
        {
            await Task.Yield();
            throw ExceptionFactory.Create(request.ExceptionName);
        }
    }

    public sealed record ThrowingVoidCommand(string ExceptionName) : ICommand;

    public sealed class ThrowingVoidCommandHandler : IRequestHandler<ThrowingVoidCommand, Result>
    {
        public async Task<Result> Handle(
            ThrowingVoidCommand request,
            CancellationToken cancellationToken
        )
        {
            await Task.Yield();
            throw ExceptionFactory.Create(request.ExceptionName);
        }
    }

    public sealed record ThrowingResultQuery(string ExceptionName) : IQuery<Result<string>>;

    public sealed class ThrowingResultQueryHandler
        : IRequestHandler<ThrowingResultQuery, Result<string>>
    {
        public async Task<Result<string>> Handle(
            ThrowingResultQuery request,
            CancellationToken cancellationToken
        )
        {
            await Task.Yield();
            throw ExceptionFactory.Create(request.ExceptionName);
        }
    }

    public sealed record ThrowingRawQuery : IQuery<string>;

    public sealed class ThrowingRawQueryHandler : IRequestHandler<ThrowingRawQuery, string>
    {
        public async Task<string> Handle(
            ThrowingRawQuery request,
            CancellationToken cancellationToken
        )
        {
            await Task.Yield();
            throw new KeyNotFoundException("raw query lookup miss");
        }
    }

    private static class ExceptionFactory
    {
        public static Exception Create(string name) =>
            name switch
            {
                nameof(KeyNotFoundException) => new KeyNotFoundException("missing entity"),
                nameof(UnauthorizedAccessException) => new UnauthorizedAccessException(
                    "not allowed"
                ),
                nameof(ArgumentException) => new ArgumentException("bad argument"),
                nameof(InvalidOperationException) => new InvalidOperationException("bad state"),
                nameof(DbUpdateConcurrencyException) => new DbUpdateConcurrencyException(
                    "concurrent update"
                ),
                nameof(NotSupportedException) => new NotSupportedException("unmapped"),
                _ => throw new ArgumentOutOfRangeException(nameof(name)),
            };
    }
}
