using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.CancelSubscription;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="CancelSubscriptionCommand"/>'s only restriction candidate is
/// <c>CustomRefundAmount</c>, read by the handler only inside
/// <c>if (request.RefundType != RefundType.None)</c> -- an ordinary cancellation with no refund
/// override leaves both fields at their CLR defaults and is unaffected, so this command implements
/// the precise per-property <see cref="IHasRestrictableFields"/> check -- see the command's own
/// remarks.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="CancelSubscriptionCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked; <c>UseFallback=false</c> throughout so the shared
/// <see cref="IFallbackDowngradeService"/> path -- verified separately to receive the same
/// RefundType/CustomRefundAmount values via a plain method call, not a second mediator dispatch
/// that could bypass this check -- is not exercised here), so a rejection here means the handler
/// genuinely never ran and the subscription genuinely never changed status.
/// </summary>
public sealed class CancelSubscriptionFieldRestrictionTests
{
    private readonly ISubscriptionRepository _subscriptionRepo =
        Substitute.For<ISubscriptionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IFeatureCache _featureCache = Substitute.For<IFeatureCache>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IFallbackDowngradeService _fallbackService =
        Substitute.For<IFallbackDowngradeService>();
    private readonly IEditionPromotionRepository _promoRepo =
        Substitute.For<IEditionPromotionRepository>();
    private readonly IFeatureOverrideRepository _overrideRepo =
        Substitute.For<IFeatureOverrideRepository>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly CancelSubscriptionCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        CancelSubscriptionCommand,
        Result
    > _behavior;
    private readonly TenantSubscription _subscription;

    private static readonly Guid TenantId = Guid.NewGuid();
    private const string EncodedTenantId = "encrypted-tenant-id";

    public CancelSubscriptionFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _idEncryption.TryDecrypt(EncodedTenantId).Returns(TenantId);

        _subscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Status = SubscriptionStatus.Active,
            IsActive = true,
            StartDate = DateTime.UtcNow.AddDays(-10),
            EndDate = DateTime.UtcNow.AddDays(20),
            TotalAmount = 100m,
        };
        _subscriptionRepo
            .GetActiveBaseAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(_subscription);
        _subscriptionRepo
            .GetByIdAsync(_subscription.Id, Arg.Any<CancellationToken>())
            .Returns(_subscription);

        _handler = new CancelSubscriptionCommandHandler(
            _subscriptionRepo,
            _idEncryption,
            _unitOfWork,
            _featureCache,
            _publisher,
            _localizer,
            Substitute.For<ILogger<CancelSubscriptionCommandHandler>>(),
            _fallbackService,
            _promoRepo,
            _overrideRepo
        );

        _behavior = new FieldRestrictionEnforcementBehavior<CancelSubscriptionCommand, Result>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(CancelSubscriptionCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsHasRestrictableFields_ForSubscriptionsResource()
    {
        var command = new CancelSubscriptionCommand(EncodedTenantId, "reason");

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        ((IHasRestrictableFields)command).RestrictableResource.Should().Be("subscriptions");
    }

    // (a) CustomRefundAmount restricted, real value sent alongside a refund -> Forbidden,
    // subscription left untouched, no SaveChanges.
    [Fact]
    public async Task Handle_CustomRefundAmountRestricted_RealValueSent_ReturnsForbidden_AndLeavesSubscriptionUnchanged()
    {
        SetRestrictedFields("subscriptions", "CustomRefundAmount");

        var command = new CancelSubscriptionCommand(
            EncodedTenantId,
            "Admin override",
            UseFallback: false,
            RefundType: RefundType.ProRata,
            CustomRefundAmount: 42.50m
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _subscription.Status.Should().Be(SubscriptionStatus.Active);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) CustomRefundAmount NOT restricted -> unchanged behavior, cancellation with custom refund succeeds.
    [Fact]
    public async Task Handle_CustomRefundAmountNotRestricted_CancelsWithCustomRefund()
    {
        SetRestrictedFields("subscriptions"); // nothing restricted

        var command = new CancelSubscriptionCommand(
            EncodedTenantId,
            "Admin override",
            UseFallback: false,
            RefundType: RefundType.ProRata,
            CustomRefundAmount: 42.50m
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _subscription.Status.Should().Be(SubscriptionStatus.Canceled);
        _subscription.RefundAmount.Should().Be(42.50m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectSubscriptionsWrite()
    {
        SetRestrictedFields("tenantfeatures", "Value");
        SetRestrictedFields("subscriptions"); // nothing restricted for this resource

        var command = new CancelSubscriptionCommand(
            EncodedTenantId,
            "Admin override",
            UseFallback: false,
            RefundType: RefundType.ProRata,
            CustomRefundAmount: 42.50m
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _subscription.Status.Should().Be(SubscriptionStatus.Canceled);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) CustomRefundAmount restricted, ORDINARY cancellation (RefundType.None, no custom
    // amount) -> passthrough succeeds. Proves a restricted admin can still cancel normally --
    // they are blocked only from ALSO attaching a custom refund override in the same call.
    [Fact]
    public async Task Handle_CustomRefundAmountRestricted_OrdinaryCancellationWithNoRefund_PassesThrough()
    {
        SetRestrictedFields("subscriptions", "CustomRefundAmount");

        var command = new CancelSubscriptionCommand(EncodedTenantId, "No refund needed");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _subscription.Status.Should().Be(SubscriptionStatus.Canceled);
        _subscription.RefundAmount.Should().Be(0m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
