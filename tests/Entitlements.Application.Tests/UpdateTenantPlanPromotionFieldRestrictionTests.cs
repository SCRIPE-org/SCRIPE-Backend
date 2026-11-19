using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantPlanPromotions.UpdateTenantPlanPromotion;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateTenantPlanPromotionCommand"/> implements
/// <see cref="IBlanketRestrictedWrite"/> rather than the precise per-property
/// <see cref="IHasRestrictableFields"/> check, because <c>DiscountValue</c> is a non-nullable
/// <c>decimal</c> the handler always assigns unconditionally and 0 is a legitimate, deliberately-
/// set business value in this domain -- see the command's own remarks for the full reasoning.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateTenantPlanPromotionCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked), so a rejection here means the handler genuinely never ran and the
/// promotion's fields genuinely never changed.
/// </summary>
public sealed class UpdateTenantPlanPromotionFieldRestrictionTests
{
    private readonly ITenantPlanPromotionRepository _promos =
        Substitute.For<ITenantPlanPromotionRepository>();
    private readonly ITenantPlanRepository _plans = Substitute.For<ITenantPlanRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateTenantPlanPromotionCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateTenantPlanPromotionCommand,
        Result
    > _behavior;
    private readonly TenantPlanPromotion _promo;

    private static readonly Guid PromoId = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();
    private const string EncodedPromoId = "encrypted-promo-id";
    private const string EncodedTenantId = "encrypted-tenant-id";
    private const decimal OriginalDiscountValue = 25m;

    public UpdateTenantPlanPromotionFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _idEncryption.TryDecrypt(EncodedPromoId).Returns(PromoId);
        _idEncryption.TryDecrypt(EncodedTenantId).Returns(TenantId);

        _promo = new TenantPlanPromotion
        {
            Id = PromoId,
            TenantId = TenantId,
            Code = "ORIGINAL",
            DiscountType = PromotionType.Percentage,
            DiscountValue = OriginalDiscountValue,
        };
        _promos.GetByIdAsync(PromoId, Arg.Any<CancellationToken>()).Returns(_promo);
        _promos
            .CodeExistsAsync(
                TenantId,
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        _handler = new UpdateTenantPlanPromotionCommandHandler(
            _promos,
            _plans,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateTenantPlanPromotionCommand,
            Result
        >(_restrictedFieldsResolver, _localizer);
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private static UpdateTenantPlanPromotionCommand BuildCommand(decimal discountValue = 50m) =>
        new(
            EncodedPromoId,
            EncodedTenantId,
            null,
            "NEWCODE",
            null,
            nameof(PromotionType.Percentage),
            discountValue,
            null,
            DateTime.UtcNow,
            null,
            true,
            null,
            null,
            false,
            false
        );

    private Task<Result> RunThroughBehavior(UpdateTenantPlanPromotionCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForTenantPlanPromotionsResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("tenantplanpromotions");
    }

    // Regression safety -- nothing restricted on "tenantplanpromotions" -- behaves exactly as
    // before, update proceeds and persists.
    [Fact]
    public async Task Handle_NothingRestrictedOnTenantPlanPromotions_UpdatesPromotion()
    {
        SetRestrictedFields("tenantplanpromotions"); // nothing restricted

        var command = BuildCommand(50m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _promo.DiscountValue.Should().Be(50m);
        _promo.Code.Should().Be("NEWCODE");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) ANY field restricted on "tenantplanpromotions" -> Forbidden, entity unchanged, no
    // SaveChanges. Blanket means the specific restricted field name is irrelevant.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnTenantPlanPromotions_ReturnsForbidden_AndLeavesPromotionUnchanged()
    {
        SetRestrictedFields("tenantplanpromotions", "DiscountValue");

        var command = BuildCommand(0m); // attacker sends the CLR default -- must still be blocked

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("DiscountValue");
        _promo.DiscountValue.Should().Be(OriginalDiscountValue);
        _promo.Code.Should().Be("ORIGINAL");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _promos.DidNotReceive().Update(Arg.Any<TenantPlanPromotion>());
    }

    // (c) restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectTenantPlanPromotionsWrite()
    {
        SetRestrictedFields("admins", "Email");
        SetRestrictedFields("tenantplanpromotions"); // nothing restricted for this resource

        var command = BuildCommand(50m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _promo.DiscountValue.Should().Be(50m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
