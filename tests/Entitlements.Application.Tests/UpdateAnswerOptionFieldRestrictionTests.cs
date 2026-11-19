using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Onboarding.UpdateAnswerOption;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateAnswerOptionCommand"/>, which shares the "onboardingquestions" resource key
/// with <see cref="Entitlements.Application.Commands.Onboarding.Questions.UpdateOnboardingQuestion.UpdateOnboardingQuestionCommand"/>
/// and <see cref="Entitlements.Application.Commands.Onboarding.UpdateAnswerOptionConditions.UpdateAnswerOptionConditionsCommand"/>.
///
/// Wires the real behavior in front of the real
/// <see cref="UpdateAnswerOptionCommandHandler.Handle"/> -- only
/// <see cref="IRestrictedFieldsResolver"/>, <see cref="ILocalizer"/>, and the handler's own
/// repository/unit-of-work dependencies are mocked -- so a rejection here means the handler
/// genuinely never ran and the option's fields genuinely never changed.
/// </summary>
public sealed class UpdateAnswerOptionFieldRestrictionTests
{
    private readonly IOnboardingAnswerOptionRepository _optionRepo =
        Substitute.For<IOnboardingAnswerOptionRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly UpdateAnswerOptionCommandHandler _handler;

    private static readonly Guid QuestionId = Guid.NewGuid();
    private static readonly Guid OptionId = Guid.NewGuid();
    private const string EncodedQuestionId = "encrypted-question-id";
    private const string EncodedOptionId = "encrypted-option-id";
    private const string OriginalLabelEn = "Original label";
    private const string OriginalSublabelEn = "Original sublabel";

    private readonly OnboardingAnswerOption _option;

    public UpdateAnswerOptionFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        _idEncryption.TryDecrypt(EncodedQuestionId).Returns(QuestionId);
        _idEncryption.TryDecrypt(EncodedOptionId).Returns(OptionId);

        _option = new OnboardingAnswerOption
        {
            Id = OptionId,
            OnboardingQuestionId = QuestionId,
            Value = "solo",
            LabelEn = OriginalLabelEn,
            LabelAr = "الأصلي",
            SublabelEn = OriginalSublabelEn,
            SublabelAr = "أصلي",
        };
        _optionRepo.GetByIdAsync(OptionId, Arg.Any<CancellationToken>()).Returns(_option);

        _handler = new UpdateAnswerOptionCommandHandler(_optionRepo, _unitOfWork, _idEncryption);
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

    private FieldRestrictionEnforcementBehavior<UpdateAnswerOptionCommand, Result> BuildBehavior(
        IRestrictedFieldsResolver resolver
    ) => new(resolver, _localizer);

    private static UpdateAnswerOptionCommand BuildCommand(
        string labelEn = "New label",
        string? sublabelEn = "New sublabel"
    ) =>
        new(
            EncodedQuestionId,
            EncodedOptionId,
            "solo",
            labelEn,
            "جديد",
            sublabelEn,
            "جديد",
            null,
            0,
            0
        );

    [Fact]
    public void Command_ImplementsHasRestrictableFields_ForOnboardingQuestionsResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        ((IHasRestrictableFields)command).RestrictableResource.Should().Be("onboardingquestions");
    }

    // (b) LabelEn NOT restricted, real value sent -> succeeds, LabelEn updated.
    [Fact]
    public async Task Handle_LabelEnNotRestricted_RealValueSent_UpdatesLabelEn()
    {
        var resolver = BuildResolver(); // nothing restricted
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(labelEn: "New label");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        _option.LabelEn.Should().Be("New label");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) LabelEn restricted, real value sent -> Forbidden, entity unchanged, no SaveChanges.
    [Fact]
    public async Task Handle_LabelEnRestricted_RealValueSent_ReturnsForbidden_AndLeavesOptionUnchanged()
    {
        var resolver = BuildResolver("LabelEn");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(labelEn: "Attacker label");

        var handlerWasCalled = false;
        RequestHandlerDelegate<Result> next = () =>
        {
            handlerWasCalled = true;
            return _handler.Handle(command, CancellationToken.None);
        };

        var result = await behavior.Handle(command, next, CancellationToken.None);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker label");
        error.Message.Should().NotContain("LabelEn");
        handlerWasCalled.Should().BeFalse();
        _option.LabelEn.Should().Be(OriginalLabelEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectWrite()
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        SetRestrictedFields(resolver, "admins", "Email");
        SetRestrictedFields(resolver, "onboardingquestions"); // nothing restricted for this resource
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(labelEn: "New label");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        _option.LabelEn.Should().Be("New label");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) SublabelEn restricted, request OMITS it (sends null) -> passthrough, no rejection.
    // Proves no false positive on ordinary omission for the nullable, unconditionally-assigned
    // field the command's doc comment records as an accepted limitation.
    [Fact]
    public async Task Handle_SublabelEnRestricted_RequestOmitsSublabelEn_PassesThrough()
    {
        var resolver = BuildResolver("SublabelEn");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(labelEn: "New label", sublabelEn: null);

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        _option.LabelEn.Should().Be("New label");
        // Accepted limitation (documented on the command): omission unconditionally clears it.
        _option.SublabelEn.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) SublabelEn restricted, real value sent -> Forbidden, entity unchanged.
    [Fact]
    public async Task Handle_SublabelEnRestricted_RealValueSent_ReturnsForbidden_AndLeavesOptionUnchanged()
    {
        var resolver = BuildResolver("SublabelEn");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(labelEn: "Attacker label", sublabelEn: "Attacker sublabel");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _option.LabelEn.Should().Be(OriginalLabelEn);
        _option.SublabelEn.Should().Be(OriginalSublabelEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
