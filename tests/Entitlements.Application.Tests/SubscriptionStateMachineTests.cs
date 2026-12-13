using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.CancelSubscription;
using Entitlements.Application.Commands.Subscriptions.ConvertTrial;
using Entitlements.Application.Commands.Subscriptions.ResumeSubscription;
using Entitlements.Application.Commands.Subscriptions.RevokeSubscription;
using Entitlements.Application.Commands.Subscriptions.SuspendSubscription;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Builders;

namespace Entitlements.Application.Tests;

/// <summary>
/// Tests for subscription state machine transitions across all 7 states.
/// Validates legal transitions and rejects illegal ones.
/// Uses the actual command handlers with all dependencies mocked.
/// </summary>
public class SubscriptionStateMachineTests
{
    private readonly ISubscriptionRepository _subscriptionRepo =
        Substitute.For<ISubscriptionRepository>();
    private readonly IEditionRepository _editionRepo = Substitute.For<IEditionRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IFeatureCache _featureCache = Substitute.For<IFeatureCache>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IFallbackDowngradeService _fallbackService =
        Substitute.For<IFallbackDowngradeService>();
    private readonly IEditionPromotionRepository _promoRepo =
        Substitute.For<IEditionPromotionRepository>();
    private readonly IFeatureOverrideRepository _overrideRepo =
        Substitute.For<IFeatureOverrideRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ISubscriptionPricingService _pricingService =
        Substitute.For<ISubscriptionPricingService>();

    public SubscriptionStateMachineTests()
    {
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task>>(0)(ci.ArgAt<CancellationToken>(1))
            );

        // Default localizer: return key as value
        _localizer[Arg.Any<string>()].Returns(x => x.Arg<string>());
        _localizer.NotFound(Arg.Any<string>()).Returns("Not found");

        // Default current user: super admin (no tenant restriction)
        _currentUser.TenantId.Returns(Guid.Empty);

        // Default pricing: free plan ($0) so ConvertTrial completes
        _pricingService
            .CalculateAsync(
                Arg.Any<Guid>(),
                Arg.Any<Currency>(),
                Arg.Any<SubscriptionType>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SubscriptionPricing(0m, 0m, 0m, 0m, 1.0m, Currency.USD, BillingCycle.Monthly)
            );
    }

    // ═══════════════════════════════════════════════════════════════
    //  Suspend: Active → Suspended, PastDue → Suspended
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Suspend_ActiveSubscription_TransitionsToSuspended()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var subscription = new SubscriptionBuilder().Active().WithTenant(tenantId).Build();
        var handler = CreateSuspendHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new SuspendSubscriptionCommand(encId, "TOS violation"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        subscription.Status.Should().Be(SubscriptionStatus.Suspended);
        subscription.IsActive.Should().BeFalse();
        subscription.SuspensionReason.Should().Be("TOS violation");
    }

    [Fact]
    public async Task Suspend_PastDueSubscription_TransitionsToSuspended()
    {
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var subscription = new SubscriptionBuilder().PastDue().WithTenant(tenantId).Build();
        var handler = CreateSuspendHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new SuspendSubscriptionCommand(encId, "Non-payment"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        subscription.Status.Should().Be(SubscriptionStatus.Suspended);
    }

    [Fact]
    public async Task Suspend_AlreadySuspended_ReturnsFailure()
    {
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var subscription = new SubscriptionBuilder().Suspended().WithTenant(tenantId).Build();
        var handler = CreateSuspendHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new SuspendSubscriptionCommand(encId, "duplicate"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Suspend_CanceledSubscription_ReturnsFailure()
    {
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var subscription = new SubscriptionBuilder().Canceled().WithTenant(tenantId).Build();
        var handler = CreateSuspendHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new SuspendSubscriptionCommand(encId, "attempt"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
    }

    // ═══════════════════════════════════════════════════════════════
    //  Cancel: Active → Canceled, PastDue → Canceled
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Cancel_ActiveSubscription_TransitionsToCanceled()
    {
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var subscription = new SubscriptionBuilder().Active().WithTenant(tenantId).Build();
        var handler = CreateCancelHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new CancelSubscriptionCommand(encId, "User requested"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        subscription.Status.Should().Be(SubscriptionStatus.Canceled);
        subscription.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Cancel_AlreadyCanceled_ReturnsFailure()
    {
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var subscription = new SubscriptionBuilder().Canceled().WithTenant(tenantId).Build();
        var handler = CreateCancelHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new CancelSubscriptionCommand(encId, "duplicate"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
    }

    // ═══════════════════════════════════════════════════════════════
    //  Invalid Tenant ID
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Suspend_InvalidTenantId_ReturnsFailure()
    {
        var handler = CreateSuspendHandler();
        _enc.TryDecrypt("invalid").Returns(Guid.Empty);

        // Act
        var result = await handler.Handle(
            new SuspendSubscriptionCommand("invalid", "test"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
    }

    // ═══════════════════════════════════════════════════════════════
    //  Subscription Not Found
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Suspend_NonExistentSubscription_ReturnsFailure()
    {
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var handler = CreateSuspendHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns((TenantSubscription?)null);

        // Act
        var result = await handler.Handle(
            new SuspendSubscriptionCommand(encId, "test"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
    }

    // ═══════════════════════════════════════════════════════════════
    //  Revoke: Any → Canceled (admin force-cancel by subscription ID)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Revoke_SuspendedSubscription_ForcesCancellation()
    {
        var subscription = new SubscriptionBuilder().Suspended().Build();
        var encSubId = "enc_sub_" + subscription.Id;
        var handler = CreateRevokeHandler();

        _enc.TryDecrypt(encSubId).Returns(subscription.Id);
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new RevokeSubscriptionCommand(encSubId),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        subscription.Status.Should().Be(SubscriptionStatus.Canceled);
        subscription.IsActive.Should().BeFalse();
    }

    // ═══════════════════════════════════════════════════════════════
    //  Convert Trial: Trialing → Active
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task ConvertTrial_TrialingSubscription_TransitionsToActive()
    {
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var subscription = new SubscriptionBuilder().Trialing().WithTenant(tenantId).Build();
        var handler = CreateConvertTrialHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new ConvertTrialCommand(encId, SubscriptionType.Monthly),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        subscription.Status.Should().Be(SubscriptionStatus.Active);
    }

    [Fact]
    public async Task ConvertTrial_ActiveSubscription_ReturnsFailure()
    {
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var subscription = new SubscriptionBuilder().Active().WithTenant(tenantId).Build();
        var handler = CreateConvertTrialHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new ConvertTrialCommand(encId, SubscriptionType.Monthly),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
    }

    // ═══════════════════════════════════════════════════════════════
    //  Resume: Suspended → Active
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Resume_SuspendedSubscription_TransitionsToActive()
    {
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var subscription = new SubscriptionBuilder().Suspended().WithTenant(tenantId).Build();
        var handler = CreateResumeHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new ResumeSubscriptionCommand(encId),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        subscription.IsActive.Should().BeTrue();
        subscription.SuspensionReason.Should().BeNull();
    }

    [Fact]
    public async Task Resume_ActiveSubscription_ReturnsFailure()
    {
        var tenantId = Guid.NewGuid();
        var encId = "enc_" + tenantId;
        var subscription = new SubscriptionBuilder().Active().WithTenant(tenantId).Build();
        var handler = CreateResumeHandler();

        _enc.TryDecrypt(encId).Returns(tenantId);
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await handler.Handle(
            new ResumeSubscriptionCommand(encId),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
    }

    // ═══════════════════════════════════════════════════════════════
    //  Helpers — construct handlers with all actual dependencies
    // ═══════════════════════════════════════════════════════════════

    private SuspendSubscriptionCommandHandler CreateSuspendHandler() =>
        new(
            _subscriptionRepo,
            _enc,
            _unitOfWork,
            _featureCache,
            _publisher,
            _localizer,
            Substitute.For<ILogger<SuspendSubscriptionCommandHandler>>(),
            _fallbackService
        );

    private CancelSubscriptionCommandHandler CreateCancelHandler() =>
        new(
            _subscriptionRepo,
            _enc,
            _unitOfWork,
            _featureCache,
            _publisher,
            _localizer,
            Substitute.For<ILogger<CancelSubscriptionCommandHandler>>(),
            _fallbackService,
            _promoRepo,
            _overrideRepo
        );

    private RevokeSubscriptionCommandHandler CreateRevokeHandler() =>
        new(
            _subscriptionRepo,
            _enc,
            _unitOfWork,
            _featureCache,
            _publisher,
            _localizer,
            _overrideRepo,
            _currentUser
        );

    private ConvertTrialCommandHandler CreateConvertTrialHandler() =>
        new(
            _subscriptionRepo,
            _editionRepo,
            _enc,
            _unitOfWork,
            _featureCache,
            _localizer,
            _pricingService
        );

    private ResumeSubscriptionCommandHandler CreateResumeHandler() =>
        new(
            _subscriptionRepo,
            _editionRepo,
            _enc,
            _unitOfWork,
            _featureCache,
            _publisher,
            _localizer,
            Substitute.For<ILogger<ResumeSubscriptionCommandHandler>>(),
            _pricingService,
            _overrideRepo
        );
}
