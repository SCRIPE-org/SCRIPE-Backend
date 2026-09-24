using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Commands.Onboarding.Rules.UpdateRecommendationRule;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using AwesomeAssertions;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateRecommendationRuleCommand"/>. Unlike the "onboardingquestions" trio, this
/// command's guarded fields (<c>Name</c>, <c>ReasonEn</c>, <c>ReasonAr</c>) are all mandatory,
/// non-nullable, and always assigned unconditionally -- so there is no "omission passes through"
/// case to prove here (the per-property check degenerates to "reject once restricted" for these
/// fields, per the command's own remarks); the omission-passthrough case is exercised instead by
/// the sibling "onboardingquestions" tests' nullable fields.
///
/// Wires the real behavior in front of the real
/// <see cref="UpdateRecommendationRuleCommandHandler.Handle"/> -- only
/// <see cref="IRestrictedFieldsResolver"/>, <see cref="ILocalizer"/>, and the handler's own
/// repository/unit-of-work dependencies are mocked -- so a rejection here means the handler
/// genuinely never ran and the rule's fields genuinely never changed.
/// </summary>
public sealed class UpdateRecommendationRuleFieldRestrictionTests
{
    private readonly IRecommendationRuleRepository _rulesRepo =
        Substitute.For<IRecommendationRuleRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly UpdateRecommendationRuleCommandHandler _handler;

    private static readonly Guid RuleId = Guid.NewGuid();
    private const string EncodedId = "encrypted-rule-id";
    private const string OriginalName = "base-solo-free";
    private const string OriginalReasonEn = "Original reason";

    private readonly RecommendationRule _rule;

    public UpdateRecommendationRuleFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _localizer.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());

        _idEncryption.TryDecrypt(EncodedId).Returns(RuleId);

        _rule = new RecommendationRule
        {
            Id = RuleId,
            Name = OriginalName,
            ConditionJson = "{\"team_size\":\"solo\"}",
            ScoreBonus = 5,
            ReasonEn = OriginalReasonEn,
            ReasonAr = "سبب أصلي",
            Priority = 1,
            IsSystem = false,
            IsDeleted = false,
        };
        _rulesRepo.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(_rule);
        _rulesRepo
            .NameExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new UpdateRecommendationRuleCommandHandler(
            _rulesRepo,
            _idEncryption,
            _unitOfWork,
            _localizer
        );
    }

    private static IRestrictedFieldsResolver BuildResolver(params string[] restrictedFields)
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        SetRestrictedFields(resolver, "onboardingrules", restrictedFields);
        return resolver;
    }

    private static void SetRestrictedFields(
        IRestrictedFieldsResolver resolver,
        string resource,
        params string[] restrictedFields
    )
    {
        var set = new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase);
        resolver.GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>()).Returns(Task.FromResult(set));
    }

    private FieldRestrictionEnforcementBehavior<UpdateRecommendationRuleCommand, Result> BuildBehavior(
        IRestrictedFieldsResolver resolver
    ) => new(resolver, _localizer);

    private static UpdateRecommendationRuleCommand BuildCommand(
        string name = "base-solo-free",
        string reasonEn = "New reason"
    ) =>
        new(
            EncodedId,
            name,
            null,
            "{\"team_size\":\"solo\"}",
            null,
            10,
            reasonEn,
            "سبب جديد",
            2
        );

    [Fact]
    public void Command_ImplementsHasRestrictableFields_ForOnboardingRulesResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        ((IHasRestrictableFields)command).RestrictableResource.Should().Be("onboardingrules");
    }

    // (b) Nothing restricted on "onboardingrules" -> behaves exactly as before.
    [Fact]
    public async Task Handle_NothingRestrictedOnOnboardingRules_UpdatesRule()
    {
        var resolver = BuildResolver(); // nothing restricted
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(name: OriginalName, reasonEn: "New reason");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        _rule.ReasonEn.Should().Be("New reason");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Name restricted, real value sent -> Forbidden, entity unchanged, no SaveChanges.
    // The rule's own Name equals the request's Name here (no rename attempted) -- restricting a
    // field the handler always assigns unconditionally must still block the whole write, because
    // "unchanged value resent" is indistinguishable from "value written" at the property level.
    [Fact]
    public async Task Handle_NameRestricted_ReturnsForbidden_AndLeavesRuleUnchanged()
    {
        var resolver = BuildResolver("Name");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(name: OriginalName, reasonEn: "Attacker reason");

        var handlerWasCalled = false;
        RequestHandlerDelegate<Result> next = () =>
        {
            handlerWasCalled = true;
            return _handler.Handle(command, CancellationToken.None);
        };

        var result = await behavior.Handle(command, next, CancellationToken.None);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker reason");
        error.Message.Should().NotContain("Name");
        handlerWasCalled.Should().BeFalse();
        _rule.ReasonEn.Should().Be(OriginalReasonEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _rulesRepo.DidNotReceive().Update(Arg.Any<RecommendationRule>());
    }

    // (a) ReasonEn restricted, independently -> Forbidden, entity unchanged.
    [Fact]
    public async Task Handle_ReasonEnRestricted_ReturnsForbidden_AndLeavesRuleUnchanged()
    {
        var resolver = BuildResolver("ReasonEn");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(name: OriginalName, reasonEn: "Attacker reason");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _rule.ReasonEn.Should().Be(OriginalReasonEn);
        _rule.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction on a DIFFERENT resource key -> unaffected passthrough. The behavior
    // resolves restricted fields keyed strictly by "onboardingrules"; a restriction on some
    // unrelated resource (including the sibling "onboardingquestions" resource) must not leak in.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectWrite()
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        SetRestrictedFields(resolver, "onboardingquestions", "LabelEn");
        SetRestrictedFields(resolver, "onboardingrules"); // nothing restricted for this resource
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand(name: OriginalName, reasonEn: "New reason");

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        _rule.ReasonEn.Should().Be("New reason");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
