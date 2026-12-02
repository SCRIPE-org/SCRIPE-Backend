using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using TestCommon.Helpers;

namespace Core.Application.Tests.Behaviors;

/// <summary>
/// Tests for <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> IN ISOLATION --
/// <see cref="IRestrictedFieldsResolver"/> and <see cref="ILocalizer"/> are mocked directly with
/// NSubstitute, and every command under test is a small test-only fake, never a real handler.
/// No real command handler is touched by any test in this file.
///
/// Per the programme's own repeated lesson (a guard is only proven by asserting the effect was
/// NOT applied, not merely that an error came back), every rejection case here asserts
/// <c>next</c> was never invoked, in addition to asserting the returned error.
/// </summary>
public class FieldRestrictionEnforcementBehaviorTests
{
    // ──────────────────────────────────────────────
    // Test-only fake commands
    // ──────────────────────────────────────────────

    private sealed record PlainCommand(string Name) : IRequest<Result<Guid>>;

    private sealed record FieldsCommand(string? Email, string? Name)
        : IRequest<Result<Guid>>,
            IHasRestrictableFields
    {
        public string RestrictableResource => "admins";
    }

    private sealed record BlanketCommand(string Payload)
        : IRequest<Result<Guid>>,
            IBlanketRestrictedWrite
    {
        public string RestrictableResource => "custom-fields";
    }

    private sealed record AliasAndDeferredCommand(
        [property: RestrictableFieldAlias("ExpectedCloseDate")] DateTime? CloseDate,
        [property: DeferRestrictedWriteCheckToHandler] decimal? Amount,
        [property: RestrictableFieldDictionary] Dictionary<string, string?>? CustomFields
    ) : IRequest<Result<Guid>>, IHasRestrictableFields
    {
        public string RestrictableResource => "crm.opportunities";
    }

    // ──────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────

    private static ILocalizer BuildLocalizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        return localizer;
    }

    private static IRestrictedFieldsResolver BuildResolver(
        string resource,
        params string[] restrictedFields
    )
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        var set = new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase);
        resolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
        return resolver;
    }

    private static FieldRestrictionEnforcementBehavior<
        TRequest,
        Result<Guid>
    > BuildBehavior<TRequest>(IRestrictedFieldsResolver resolver)
        where TRequest : notnull => new(resolver, BuildLocalizer());

    // ──────────────────────────────────────────────
    // No marker → passthrough
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_NoMarker_ShouldCallNextAndNeverConsultResolver()
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        var behavior = BuildBehavior<PlainCommand>(resolver);

        var expectedId = Guid.NewGuid();
        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();
        next().Returns(Result.Success(expectedId));

        var result = await behavior.Handle(
            new PlainCommand("irrelevant"),
            next,
            CancellationToken.None
        );

        result.ShouldBeSuccess().Should().Be(expectedId);
        await next.Received(1)();
        await resolver.DidNotReceiveWithAnyArgs().GetRestrictedFieldsAsync(default!, default);
    }

    // ──────────────────────────────────────────────
    // Marker present + empty restricted set → passthrough
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_HasRestrictableFields_EmptyRestrictedSet_ShouldCallNext()
    {
        var resolver = BuildResolver(
            "admins" /* no restricted fields */
        );
        var behavior = BuildBehavior<FieldsCommand>(resolver);

        var expectedId = Guid.NewGuid();
        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();
        next().Returns(Result.Success(expectedId));

        var result = await behavior.Handle(
            new FieldsCommand(Email: "someone@example.com", Name: "Someone"),
            next,
            CancellationToken.None
        );

        result.ShouldBeSuccess().Should().Be(expectedId);
        await next.Received(1)();
    }

    [Fact]
    public async Task Handle_BlanketRestrictedWrite_EmptyRestrictedSet_ShouldCallNext()
    {
        var resolver = BuildResolver(
            "custom-fields" /* no restricted fields */
        );
        var behavior = BuildBehavior<BlanketCommand>(resolver);

        var expectedId = Guid.NewGuid();
        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();
        next().Returns(Result.Success(expectedId));

        var result = await behavior.Handle(
            new BlanketCommand("payload"),
            next,
            CancellationToken.None
        );

        result.ShouldBeSuccess().Should().Be(expectedId);
        await next.Received(1)();
    }

    // ──────────────────────────────────────────────
    // IHasRestrictableFields: restricted property left at its type default → passthrough
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_HasRestrictableFields_RestrictedPropertyAtDefault_ShouldCallNext()
    {
        var resolver = BuildResolver("admins", "Email");
        var behavior = BuildBehavior<FieldsCommand>(resolver);

        var expectedId = Guid.NewGuid();
        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();
        next().Returns(Result.Success(expectedId));

        // Email (restricted) is left null -- the type default for string? -- so this must pass.
        var result = await behavior.Handle(
            new FieldsCommand(Email: null, Name: "Someone"),
            next,
            CancellationToken.None
        );

        result.ShouldBeSuccess().Should().Be(expectedId);
        await next.Received(1)();
    }

    // ──────────────────────────────────────────────
    // IHasRestrictableFields: restricted property given a real value → Forbidden, next NEVER invoked
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_HasRestrictableFields_RestrictedPropertyWithRealValue_ShouldReturnForbiddenAndNeverCallNext()
    {
        var resolver = BuildResolver("admins", "Email");
        var behavior = BuildBehavior<FieldsCommand>(resolver);

        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();

        var result = await behavior.Handle(
            new FieldsCommand(Email: "someone@example.com", Name: "Someone"),
            next,
            CancellationToken.None
        );

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("someone@example.com"); // never leaks the value
        error.Message.Should().NotContain("Email"); // never names the specific field
        await next.DidNotReceive()();
    }

    // ──────────────────────────────────────────────
    // IHasRestrictableFields: a NON-restricted property given a real value → passthrough
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_HasRestrictableFields_NonRestrictedPropertyWithRealValue_ShouldCallNext()
    {
        var resolver = BuildResolver("admins", "Email");
        var behavior = BuildBehavior<FieldsCommand>(resolver);

        var expectedId = Guid.NewGuid();
        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();
        next().Returns(Result.Success(expectedId));

        // Only Name (not restricted) carries a real value; Email (restricted) stays null.
        var result = await behavior.Handle(
            new FieldsCommand(Email: null, Name: "Someone"),
            next,
            CancellationToken.None
        );

        result.ShouldBeSuccess().Should().Be(expectedId);
        await next.Received(1)();
    }

    // ──────────────────────────────────────────────
    // IBlanketRestrictedWrite: ANY non-empty restricted set → Forbidden, next NEVER invoked
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_BlanketRestrictedWrite_AnyRestrictedField_ShouldReturnForbiddenAndNeverCallNext()
    {
        // The restriction doesn't even need to name a field this command touches -- blanket
        // means ANY restriction on the resource refuses the whole write.
        var resolver = BuildResolver("custom-fields", "SomeUnrelatedField");
        var behavior = BuildBehavior<BlanketCommand>(resolver);

        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();

        var result = await behavior.Handle(
            new BlanketCommand("payload"),
            next,
            CancellationToken.None
        );

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        await next.DidNotReceive()();
    }

    // ──────────────────────────────────────────────
    // Attribute semantics: Alias, Dictionary, and Deferred handler check
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_RestrictableFieldAlias_MapsAliasNameAgainstRestrictedSet()
    {
        var resolver = BuildResolver("crm.opportunities", "ExpectedCloseDate");
        var behavior = BuildBehavior<AliasAndDeferredCommand>(resolver);

        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();

        var result = await behavior.Handle(
            new AliasAndDeferredCommand(
                CloseDate: DateTime.UtcNow.AddDays(7),
                Amount: null,
                CustomFields: null
            ),
            next,
            CancellationToken.None
        );

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        await next.DidNotReceive()();
    }

    [Fact]
    public async Task Handle_RestrictableFieldDictionary_BlocksRestrictedKeysAndPermitsSafeKeys()
    {
        var resolver = BuildResolver("crm.opportunities", "SecretMargin");
        var behavior = BuildBehavior<AliasAndDeferredCommand>(resolver);

        var blockedNext = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();
        var blocked = await behavior.Handle(
            new AliasAndDeferredCommand(
                CloseDate: null,
                Amount: null,
                CustomFields: new Dictionary<string, string?> { ["secretMargin"] = "42%" }
            ),
            blockedNext,
            CancellationToken.None
        );

        blocked.ShouldBeFailure(ErrorCodes.FieldRestricted).Type.Should().Be(ErrorType.Forbidden);
        await blockedNext.DidNotReceive()();

        var allowedId = Guid.NewGuid();
        var allowedNext = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();
        allowedNext().Returns(Result.Success(allowedId));

        var allowed = await behavior.Handle(
            new AliasAndDeferredCommand(
                CloseDate: null,
                Amount: null,
                CustomFields: new Dictionary<string, string?> { ["PublicRegion"] = "MENA" }
            ),
            allowedNext,
            CancellationToken.None
        );

        allowed.ShouldBeSuccess().Should().Be(allowedId);
        await allowedNext.Received(1)();
    }

    [Fact]
    public async Task Handle_DeferRestrictedWriteCheckToHandler_PassesThroughToHandlerDiff()
    {
        var resolver = BuildResolver("crm.opportunities", "Amount");
        var behavior = BuildBehavior<AliasAndDeferredCommand>(resolver);

        var expectedId = Guid.NewGuid();
        var next = Substitute.For<RequestHandlerDelegate<Result<Guid>>>();
        next().Returns(Result.Success(expectedId));

        var result = await behavior.Handle(
            new AliasAndDeferredCommand(CloseDate: null, Amount: 0m, CustomFields: null),
            next,
            CancellationToken.None
        );

        result.ShouldBeSuccess().Should().Be(expectedId);
        await next.Received(1)();
    }
}
