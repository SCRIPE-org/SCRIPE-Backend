using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Onboarding.UpdateAnswerOptionConditions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateAnswerOptionConditionsCommand"/> is a full-replace
/// surface (<c>option.Conditions.Clear()</c> then rebuilt wholesale from the request's DTO list),
/// so it implements <see cref="IBlanketRestrictedWrite"/> rather than the precise per-property
/// <see cref="IHasRestrictableFields"/> check -- see the command's own remarks.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateAnswerOptionConditionsCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/>, <see cref="ILocalizer"/>, and the handler's own
/// repository/unit-of-work dependencies are mocked), so a rejection here means the handler
/// genuinely never ran and the option's Conditions collection genuinely never changed.
/// </summary>
public sealed class UpdateAnswerOptionConditionsFieldRestrictionTests
{
    private readonly IOnboardingAnswerOptionRepository _optionRepo =
        Substitute.For<IOnboardingAnswerOptionRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly UpdateAnswerOptionConditionsCommandHandler _handler;

    private static readonly Guid OptionId = Guid.NewGuid();
    private const string EncodedOptionId = "encrypted-option-id";

    private readonly OnboardingAnswerOption _option;

    public UpdateAnswerOptionConditionsFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        _idEncryption.TryDecrypt(EncodedOptionId).Returns(OptionId);

        _option = new OnboardingAnswerOption
        {
            Id = OptionId,
            OnboardingQuestionId = Guid.NewGuid(),
            Value = "solo",
            LabelEn = "Just me",
            LabelAr = "أنا فقط",
        };
        _option.Conditions.Add(
            new OnboardingAnswerOptionCondition
            {
                Id = Guid.NewGuid(),
                AnswerOptionId = OptionId,
                DependsOnQuestionKey = "original_key",
                MatchValues = ["original_value"],
                MatchMode = ConditionMatchMode.AnyOf,
            }
        );

        _optionRepo.GetWithConditionsAsync(OptionId, Arg.Any<CancellationToken>()).Returns(_option);

        _handler = new UpdateAnswerOptionConditionsCommandHandler(
            _optionRepo,
            _unitOfWork,
            _idEncryption
        );
    }

    private static IRestrictedFieldsResolver BuildResolver(params string[] restrictedFields)
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        SetRestrictedFields(resolver, "onboardingquestions", restrictedFields);
        return resolver;
    }

    private static void SetRestrictedFields(
        IRestrictedFieldsResolver resolver,
        string resource,
        params string[] restrictedFields
    )
    {
        var set = new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase);
        resolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private FieldRestrictionEnforcementBehavior<
        UpdateAnswerOptionConditionsCommand,
        Result
    > BuildBehavior(IRestrictedFieldsResolver resolver) => new(resolver, _localizer);

    private static UpdateAnswerOptionConditionsCommand BuildCommand() =>
        new(EncodedOptionId, [new AnswerOptionConditionDto("new_key", ["new_value"], "AnyOf")]);

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForOnboardingQuestionsResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("onboardingquestions");
    }

    // (b) nothing restricted on "onboardingquestions" -> behaves exactly as before: conditions
    // are cleared and rebuilt from the request.
    [Fact]
    public async Task Handle_NothingRestrictedOnOnboardingQuestions_ReplacesConditions()
    {
        var resolver =
            BuildResolver( /* nothing restricted */
            );
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand();

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        _option.Conditions.Should().ContainSingle(c => c.DependsOnQuestionKey == "new_key");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) ANY field restricted on "onboardingquestions" -> Forbidden, and the
    // clear-then-rebuild NEVER runs -- asserted directly against the tracked entity, not just
    // the returned error, since a partially-executed full-replace is the whole risk this handler
    // carries.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnOnboardingQuestions_ReturnsForbidden_AndConditionsUnchanged()
    {
        var resolver = BuildResolver("SomeUnrelatedRestrictedField");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand();

        var handlerWasCalled = false;
        RequestHandlerDelegate<Result> next = () =>
        {
            handlerWasCalled = true;
            return _handler.Handle(command, CancellationToken.None);
        };

        var result = await behavior.Handle(command, next, CancellationToken.None);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);

        handlerWasCalled.Should().BeFalse();
        _option.Conditions.Should().ContainSingle(c => c.DependsOnQuestionKey == "original_key");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectWrite()
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        SetRestrictedFields(resolver, "admins", "Email");
        SetRestrictedFields(resolver, "onboardingquestions"); // nothing restricted for this resource
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand();

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        _option.Conditions.Should().ContainSingle(c => c.DependsOnQuestionKey == "new_key");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
