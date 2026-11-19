using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateEditionPromotionCommand"/> is fully patch-safe
/// (<c>Name</c>/<c>Description</c> via <c>!= null</c>, <c>IsActive</c>/<c>ValidUntil</c>/
/// <c>MaxRedemptions</c> via <c>.HasValue</c>), so it implements the precise per-property
/// <see cref="IHasRestrictableFields"/> check.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateEditionPromotionCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked), so a rejection here means the handler genuinely never ran and the
/// promotion's fields genuinely never changed.
/// </summary>
public sealed class UpdateEditionPromotionFieldRestrictionTests
{
    private readonly IEditionPromotionRepository _promoRepo =
        Substitute.For<IEditionPromotionRepository>();
    private readonly IEditionRepository _editionRepo = Substitute.For<IEditionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateEditionPromotionCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateEditionPromotionCommand,
        Result
    > _behavior;
    private readonly EditionPromotion _promo;

    private static readonly Guid PromoId = Guid.NewGuid();
    private static readonly Guid EditionId = Guid.NewGuid();
    private const string EncodedPromoId = "encrypted-promo-id";
    private const string OriginalName = "Original Promo Name";

    public UpdateEditionPromotionFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _idEncryption.TryDecrypt(EncodedPromoId).Returns(PromoId);

        _promo = new EditionPromotion
        {
            Id = PromoId,
            EditionId = EditionId,
            Name = OriginalName,
            Type = PromotionType.Percentage,
        };
        _promoRepo.GetByIdAsync(PromoId, Arg.Any<CancellationToken>()).Returns(_promo);
        _editionRepo
            .GetByIdAsync(EditionId, Arg.Any<CancellationToken>())
            .Returns(
                new Edition
                {
                    Id = EditionId,
                    Name = "Enterprise",
                    IsSelfServiceEnabled = true,
                    IsContactSalesOnly = false,
                    IsDeleted = false,
                }
            );

        _handler = new UpdateEditionPromotionCommandHandler(
            _promoRepo,
            _editionRepo,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateEditionPromotionCommand, Result>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private void SetRestrictedFields(params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("promotions", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateEditionPromotionCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsHasRestrictableFields_ForPromotionsResource()
    {
        var command = new UpdateEditionPromotionCommand(
            EncodedPromoId,
            null,
            null,
            null,
            null,
            null
        );

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        ((IHasRestrictableFields)command).RestrictableResource.Should().Be("promotions");
    }

    // (a) Name NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_NameNotRestricted_RealValueSent_UpdatesName()
    {
        SetRestrictedFields(); // nothing restricted for "promotions"

        var command = new UpdateEditionPromotionCommand(
            EncodedPromoId,
            "New Promo Name",
            null,
            null,
            null,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _promo.Name.Should().Be("New Promo Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Name restricted, real value sent -> Forbidden, promo.Name left unchanged.
    [Fact]
    public async Task Handle_NameRestricted_RealValueSent_ReturnsForbidden_AndLeavesNameUnchanged()
    {
        SetRestrictedFields("Name");

        var command = new UpdateEditionPromotionCommand(
            EncodedPromoId,
            "Attacker Promo Name",
            null,
            null,
            null,
            null
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Promo Name");
        error.Message.Should().NotContain("Name");
        _promo.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction on a DIFFERENT field (Description), Name restricted request omits Name
    // handled separately below; this covers restriction on an unrelated field passing through.
    [Fact]
    public async Task Handle_DescriptionRestricted_NameSentUnrestricted_PassesThrough()
    {
        SetRestrictedFields("Description");

        var command = new UpdateEditionPromotionCommand(
            EncodedPromoId,
            "New Promo Name",
            null, // Description omitted -- restricted but not sent
            null,
            null,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _promo.Name.Should().Be("New Promo Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Name restricted, request OMITS Name (sends null, the normal patch "not touching this
    // field" case) -> passthrough, no rejection, promo.Name left unchanged because the handler's
    // own `!= null` guard never assigns it -- proves no false positive on ordinary omission.
    [Fact]
    public async Task Handle_NameRestricted_RequestOmitsName_PassesThrough_AndLeavesNameUnchanged()
    {
        SetRestrictedFields("Name");

        var command = new UpdateEditionPromotionCommand(
            EncodedPromoId,
            null, // Name omitted
            "New Description",
            null,
            null,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _promo.Name.Should().Be(OriginalName);
        _promo.Description.Should().Be("New Description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
