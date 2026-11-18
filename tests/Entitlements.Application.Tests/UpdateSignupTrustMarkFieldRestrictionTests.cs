using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.SignupContent.UpdateSignupTrustMark;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateSignupTrustMarkCommand"/> implements the precise
/// per-property <see cref="IHasRestrictableFields"/> check under the shared "signupcontent"
/// resource key.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateSignupTrustMarkCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked), so a rejection here means the handler genuinely never ran and the
/// trust mark's fields genuinely never changed.
/// </summary>
public sealed class UpdateSignupTrustMarkFieldRestrictionTests
{
    private readonly ISignupTrustMarkRepository _repo =
        Substitute.For<ISignupTrustMarkRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateSignupTrustMarkCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateSignupTrustMarkCommand,
        Result
    > _behavior;
    private readonly SignupTrustMark _mark;

    private static readonly Guid MarkId = Guid.NewGuid();
    private const string EncodedMarkId = "encrypted-mark-id";
    private const string OriginalLabelEn = "Original Label En";
    private const string OriginalLabelAr = "Original Label Ar";

    public UpdateSignupTrustMarkFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        _idEncryption.TryDecrypt(EncodedMarkId).Returns(MarkId);

        _mark = new SignupTrustMark
        {
            Id = MarkId,
            Key = "original",
            Kind = TrustMarkKind.Compliance,
            LabelEn = OriginalLabelEn,
            LabelAr = OriginalLabelAr,
        };
        _repo.GetByIdAsync(MarkId, Arg.Any<CancellationToken>()).Returns(_mark);

        _handler = new UpdateSignupTrustMarkCommandHandler(_repo, _unitOfWork, _idEncryption);

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateSignupTrustMarkCommand, Result>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private void SetRestrictedFields(params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("signupcontent", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private static UpdateSignupTrustMarkCommand BuildCommand(
        string labelEn = "New Label En",
        string labelAr = "New Label Ar"
    ) => new(EncodedMarkId, nameof(TrustMarkKind.Compliance), labelEn, labelAr, null, null, false);

    private Task<Result> RunThroughBehavior(UpdateSignupTrustMarkCommand command) =>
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

    // (a) LabelEn NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_LabelEnNotRestricted_RealValueSent_UpdatesLabelEn()
    {
        SetRestrictedFields(); // nothing restricted for "signupcontent"

        var command = BuildCommand(labelEn: "New Label En");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _mark.LabelEn.Should().Be("New Label En");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) LabelEn restricted, real value sent -> Forbidden, mark.LabelEn left unchanged.
    [Fact]
    public async Task Handle_LabelEnRestricted_RealValueSent_ReturnsForbidden_AndLeavesLabelEnUnchanged()
    {
        SetRestrictedFields("LabelEn");

        var command = BuildCommand(labelEn: "Attacker Label En");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Label En");
        error.Message.Should().NotContain("LabelEn");
        _mark.LabelEn.Should().Be(OriginalLabelEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction on a DIFFERENT field (LabelAr) does not block an update that only touches
    // LabelEn's counterpart -- unaffected passthrough for the unrestricted field.
    [Fact]
    public async Task Handle_LabelArRestricted_LabelEnSentUnrestricted_ReturnsForbidden_BecauseLabelArIsAlwaysSent()
    {
        // LabelAr is a mandatory (non-nullable) field on this command -- every update carries a
        // real value for it, so restricting LabelAr blocks the whole write even though the
        // caller's intent was only to change LabelEn. This proves the precise check still
        // catches a restricted mandatory field rather than silently accepting it.
        SetRestrictedFields("LabelAr");

        var command = BuildCommand(labelEn: "New Label En", labelAr: "New Label Ar");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _mark.LabelEn.Should().Be(OriginalLabelEn);
        _mark.LabelAr.Should().Be(OriginalLabelAr);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Restriction on a DIFFERENT resource key entirely -> unaffected passthrough.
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

        var command = BuildCommand(labelEn: "New Label En");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _mark.LabelEn.Should().Be("New Label En");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
