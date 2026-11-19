using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.SignupContent.UpdateSignupCustomerLogo;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateSignupCustomerLogoCommand"/> implements the precise
/// per-property <see cref="IHasRestrictableFields"/> check under the shared "signupcontent"
/// resource key.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateSignupCustomerLogoCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked), so a rejection here means the handler genuinely never ran and the
/// logo's fields genuinely never changed.
/// </summary>
public sealed class UpdateSignupCustomerLogoFieldRestrictionTests
{
    private readonly ISignupCustomerLogoRepository _repo =
        Substitute.For<ISignupCustomerLogoRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateSignupCustomerLogoCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateSignupCustomerLogoCommand,
        Result
    > _behavior;
    private readonly SignupCustomerLogo _logo;

    private static readonly Guid LogoId = Guid.NewGuid();
    private const string EncodedLogoId = "encrypted-logo-id";
    private const string OriginalName = "Original Customer Name";
    private const string OriginalAssetUrl = "/seed/logos/original.svg";

    public UpdateSignupCustomerLogoFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        _idEncryption.TryDecrypt(EncodedLogoId).Returns(LogoId);

        _logo = new SignupCustomerLogo
        {
            Id = LogoId,
            Key = "original",
            Name = OriginalName,
            AssetUrl = OriginalAssetUrl,
        };
        _repo.GetByIdAsync(LogoId, Arg.Any<CancellationToken>()).Returns(_logo);

        _handler = new UpdateSignupCustomerLogoCommandHandler(_repo, _unitOfWork, _idEncryption);

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateSignupCustomerLogoCommand,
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

    private Task<Result> RunThroughBehavior(UpdateSignupCustomerLogoCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsHasRestrictableFields_ForSignupContentResource()
    {
        var command = new UpdateSignupCustomerLogoCommand(
            EncodedLogoId,
            "Any",
            "/seed/logos/any.svg",
            false
        );

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        ((IHasRestrictableFields)command).RestrictableResource.Should().Be("signupcontent");
    }

    // (a) Name NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_NameNotRestricted_RealValueSent_UpdatesName()
    {
        SetRestrictedFields(); // nothing restricted for "signupcontent"

        var command = new UpdateSignupCustomerLogoCommand(
            EncodedLogoId,
            "New Customer Name",
            OriginalAssetUrl,
            false
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _logo.Name.Should().Be("New Customer Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Name restricted, real value sent -> Forbidden, logo.Name left unchanged.
    [Fact]
    public async Task Handle_NameRestricted_RealValueSent_ReturnsForbidden_AndLeavesNameUnchanged()
    {
        SetRestrictedFields("Name");

        var command = new UpdateSignupCustomerLogoCommand(
            EncodedLogoId,
            "Attacker Customer Name",
            OriginalAssetUrl,
            false
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Customer Name");
        error.Message.Should().NotContain("Name");
        _logo.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction on a DIFFERENT resource key -> unaffected passthrough.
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

        var command = new UpdateSignupCustomerLogoCommand(
            EncodedLogoId,
            "New Customer Name",
            OriginalAssetUrl,
            false
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _logo.Name.Should().Be("New Customer Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
