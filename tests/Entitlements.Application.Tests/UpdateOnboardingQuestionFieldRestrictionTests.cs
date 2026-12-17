using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Onboarding.Questions.UpdateOnboardingQuestion;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateOnboardingQuestionCommand"/>, which shares the "onboardingquestions" resource
/// key with <see cref="Entitlements.Application.Commands.Onboarding.UpdateAnswerOption.UpdateAnswerOptionCommand"/>
/// and <see cref="Entitlements.Application.Commands.Onboarding.UpdateAnswerOptionConditions.UpdateAnswerOptionConditionsCommand"/>.
///
/// Wires the real behavior in front of the real
/// <see cref="UpdateOnboardingQuestionCommandHandler.Handle"/> -- only
/// <see cref="IRestrictedFieldsResolver"/>, <see cref="ILocalizer"/>, and the handler's own
/// repository/unit-of-work dependencies are mocked -- so a rejection here means the handler
/// genuinely never ran and the question's fields genuinely never changed. The nested
/// <c>Options</c> sync (a separate, unprotected write sub-surface per the command's own remarks)
/// is deliberately kept out of scope for every case here by sending an empty <c>Options</c> list.
/// </summary>
public sealed class UpdateOnboardingQuestionFieldRestrictionTests
{
    private readonly IOnboardingQuestionRepository _questionRepo =
        Substitute.For<IOnboardingQuestionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly UpdateOnboardingQuestionCommandHandler _handler;

    private static readonly Guid QuestionId = Guid.NewGuid();
    private const string EncodedId = "encrypted-question-id";
    private const string OriginalLabelEn = "Original label";
    private const string OriginalHintEn = "Original hint";

    private readonly OnboardingQuestion _question;

    public UpdateOnboardingQuestionFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _localizer.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());

        _idEncryption.TryDecrypt(EncodedId).Returns(QuestionId);

        _question = new OnboardingQuestion
        {
            Id = QuestionId,
            Key = "team_size",
            QuestionType = QuestionType.SingleSelect,
            MinSelections = 1,
            MaxSelections = 1,
            IsRequired = true,
            SortOrder = 0,
            LabelEn = OriginalLabelEn,
            LabelAr = "الأصلي",
            HintEn = OriginalHintEn,
            HintAr = "تلميح أصلي",
            IsSystem = false,
            IsDeleted = false,
            Options = new List<OnboardingAnswerOption>(),
        };

        _questionRepo
            .GetWithOptionsTrackedAsync(QuestionId, Arg.Any<CancellationToken>())
            .Returns(_question);
        _questionRepo
            .KeyExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new UpdateOnboardingQuestionCommandHandler(
            _questionRepo,
            _idEncryption,
            _unitOfWork,
            _localizer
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
        UpdateOnboardingQuestionCommand,
        Result
    > BuildBehavior(IRestrictedFieldsResolver resolver) => new(resolver, _localizer);

    private static UpdateOnboardingQuestionCommand BuildCommand(
        string labelEn = "New label",
        string? hintEn = "New hint"
    ) =>
        new(
            EncodedId,
            "team_size",
            null,
            "SingleSelect",
            1,
            1,
            true,
            0,
            null,
            null,
            labelEn,
            "عربي جديد",
            hintEn,
            "تلميح جديد",
            null,
            []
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
        _question.LabelEn.Should().Be("New label");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) LabelEn restricted, real value sent -> Forbidden, entity unchanged, no SaveChanges.
    [Fact]
    public async Task Handle_LabelEnRestricted_RealValueSent_ReturnsForbidden_AndLeavesQuestionUnchanged()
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
        _question.LabelEn.Should().Be(OriginalLabelEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _questionRepo.DidNotReceive().Update(Arg.Any<OnboardingQuestion>());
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
        _question.LabelEn.Should().Be("New label");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) HintEn restricted, request OMITS it (sends null) -> passthrough, no rejection. Proves
    // no false positive on ordinary omission for the nullable, unconditionally-assigned field
    // the command's doc comment records as an accepted limitation.
    [Fact]
    public async Task Handle_HintEnRestricted_RequestOmitsHintEn_PassesThrough()
    {
        var resolver = BuildResolver("HintEn");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(labelEn: "New label", hintEn: null);

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        _question.LabelEn.Should().Be("New label");
        // Accepted limitation (documented on the command): omission unconditionally clears it.
        _question.HintEn.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) HintEn restricted, real value sent -> Forbidden, entity unchanged.
    [Fact]
    public async Task Handle_HintEnRestricted_RealValueSent_ReturnsForbidden_AndLeavesQuestionUnchanged()
    {
        var resolver = BuildResolver("HintEn");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(labelEn: "Attacker label", hintEn: "Attacker hint");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _question.LabelEn.Should().Be(OriginalLabelEn);
        _question.HintEn.Should().Be(OriginalHintEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
