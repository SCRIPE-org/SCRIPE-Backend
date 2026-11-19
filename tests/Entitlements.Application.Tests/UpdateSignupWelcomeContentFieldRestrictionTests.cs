using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.SignupContent.UpdateSignupWelcomeContent;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateSignupWelcomeContentCommand"/> implements the precise
/// per-property <see cref="IHasRestrictableFields"/> check under the shared "signupcontent"
/// resource key, wired for consistency even though there is no live restriction candidate today
/// (marketing copy singleton, "no partial update" by design) -- see the command's own remarks.
/// <see cref="UpdateSignupWelcomeContentCommand.HeadlineEn"/> is used as the test stand-in
/// property.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateSignupWelcomeContentCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked), so a rejection here means the handler genuinely never ran and the
/// content row genuinely never changed.
/// </summary>
public sealed class UpdateSignupWelcomeContentFieldRestrictionTests
{
    private readonly ISignupWelcomeContentRepository _repo =
        Substitute.For<ISignupWelcomeContentRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateSignupWelcomeContentCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateSignupWelcomeContentCommand,
        Result
    > _behavior;
    private readonly SignupWelcomeContent _existing;

    private const string OriginalHeadlineEn = "Original Headline En";

    public UpdateSignupWelcomeContentFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        _existing = new SignupWelcomeContent
        {
            Id = Guid.NewGuid(),
            Key = "default",
            HeadlineEn = OriginalHeadlineEn,
            HeadlineAr = "Original Headline Ar",
            SubcopyEn = "Original Subcopy En",
            SubcopyAr = "Original Subcopy Ar",
            CtaLabelEn = "Original CTA En",
            CtaLabelAr = "Original CTA Ar",
            TrustedByCount = 100,
            TrustedByLabelEn = "Original Trusted En",
            TrustedByLabelAr = "Original Trusted Ar",
        };
        _repo.GetByKeyAsync("default", Arg.Any<CancellationToken>()).Returns(_existing);

        _handler = new UpdateSignupWelcomeContentCommandHandler(_repo, _unitOfWork);

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateSignupWelcomeContentCommand,
            Result
        >(_restrictedFieldsResolver, _localizer);
    }

    private void SetRestrictedFields(params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("signupcontent", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private static UpdateSignupWelcomeContentCommand BuildCommand(
        string headlineEn = "New Headline En"
    ) =>
        new(
            headlineEn,
            "New Headline Ar",
            "New Subcopy En",
            "New Subcopy Ar",
            "New CTA En",
            "New CTA Ar",
            200,
            "New Trusted En",
            "New Trusted Ar"
        );

    private Task<Result> RunThroughBehavior(UpdateSignupWelcomeContentCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsHasRestrictableFields_ForSignupContentResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        ((IHasRestrictableFields)command).RestrictableResource.Should().Be("signupcontent");
    }

    // (a) HeadlineEn NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_HeadlineEnNotRestricted_RealValueSent_UpdatesHeadlineEn()
    {
        SetRestrictedFields(); // nothing restricted for "signupcontent"

        var command = BuildCommand("New Headline En");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _existing.HeadlineEn.Should().Be("New Headline En");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) HeadlineEn restricted, real value sent -> Forbidden, row left unchanged.
    [Fact]
    public async Task Handle_HeadlineEnRestricted_RealValueSent_ReturnsForbidden_AndLeavesContentUnchanged()
    {
        SetRestrictedFields("HeadlineEn");

        var command = BuildCommand("Attacker Headline En");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Headline En");
        error.Message.Should().NotContain("HeadlineEn");
        _existing.HeadlineEn.Should().Be(OriginalHeadlineEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectSignupContentWrite()
    {
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("admins", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new HashSet<string>(new[] { "Email" }, StringComparer.OrdinalIgnoreCase)
                )
            );
        SetRestrictedFields(); // nothing restricted for "signupcontent"

        var command = BuildCommand("New Headline En");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _existing.HeadlineEn.Should().Be("New Headline En");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
