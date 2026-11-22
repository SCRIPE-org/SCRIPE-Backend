using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.Events;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Events;
using Marketplace.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Marketplace.Application.Tests;

/// <summary>
/// Covers <see cref="RetryFailedPayoutCommandHandler"/> — the retry/reconciliation path for a
/// payout that landed on <see cref="PayoutStatus.Failed"/>. Before this handler existed, a
/// Failed payout had no way back: <see cref="ProcessPayoutCommandHandler"/>'s own guard
/// permanently rejects non-Pending payouts, and the monthly payout batch job's dedup check
/// treats any existing row for a developer/period (regardless of status) as "already handled."
///
/// The retry handler re-enters the exact same <see cref="PayoutSettlementExecutor"/>
/// claim/settle mechanism <see cref="ProcessPayoutCommandHandler"/> uses, so these tests mirror
/// <c>ProcessPayoutCommandHandlerTests</c>'s shape (concurrency guard, Paid transition, Failed
/// fallback) with a Failed starting state instead of Pending.
/// </summary>
public sealed class RetryFailedPayoutCommandHandlerTests
{
    private readonly IDeveloperPayoutRepository _payoutRepo =
        Substitute.For<IDeveloperPayoutRepository>();
    private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly IDomainEventPublisher _eventPublisher =
        Substitute.For<IDomainEventPublisher>();
    private readonly ILogger<RetryFailedPayoutCommandHandler> _logger = Substitute.For<
        ILogger<RetryFailedPayoutCommandHandler>
    >();

    private RetryFailedPayoutCommandHandler CreateHandler() =>
        new(_payoutRepo, _uow, _eventPublisher, _logger);

    private static DeveloperPayout CreateFailedPayout(Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            DeveloperProfileId = Guid.NewGuid(),
            Amount = 100m,
            Currency = "USD",
            PeriodStart = DateTime.UtcNow.AddMonths(-1),
            PeriodEnd = DateTime.UtcNow,
            Status = PayoutStatus.Failed,
        };

    /// <summary>
    /// Stand-in for Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException, matched by the
    /// executor via ex.GetType().Name -- see PayoutSettlementExecutor for why.
    /// </summary>
    private sealed class DbUpdateConcurrencyException : Exception { }

    [Fact]
    public async Task Handle_FailedPayout_TransitionsToPaidAndPublishesEvent()
    {
        // Arrange
        var payout = CreateFailedPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var command = new RetryFailedPayoutCommand(payout.Id, "tr_retry_123");

        // Act
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert: retry drives a Failed payout through the same Processing -> Paid transition.
        result.IsSuccess.Should().BeTrue();
        payout.Status.Should().Be(PayoutStatus.Paid);
        payout.StripeTransferId.Should().Be("tr_retry_123");
        await _uow.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<PayoutProcessedEvent>(e =>
                    e.PayoutId == payout.Id
                    && e.DeveloperProfileId == payout.DeveloperProfileId
                    && e.Amount == payout.Amount
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(PayoutStatus.Pending)]
    [InlineData(PayoutStatus.Processing)]
    [InlineData(PayoutStatus.Paid)]
    public async Task Handle_NonFailedPayout_RejectedByGuard(PayoutStatus status)
    {
        // Arrange: only a Failed payout is retryable. A Pending payout must go through
        // ProcessPayoutCommand instead; Processing/Paid must not be touched by retry at all.
        var payout = CreateFailedPayout();
        payout.Status = status;
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var command = new RetryFailedPayoutCommand(payout.Id, null);

        // Act
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        payout.Status.Should().Be(status);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<PayoutProcessedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PayoutNotFound_ReturnsNotFound()
    {
        // Arrange
        var missingId = Guid.NewGuid();
        _payoutRepo
            .GetByIdAsync(missingId, Arg.Any<CancellationToken>())
            .Returns((DeveloperPayout?)null);
        var command = new RetryFailedPayoutCommand(missingId, null);

        // Act
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConcurrentRetryClaim_RejectsSecondCallerAndDoesNotProceedToPaid()
    {
        // Arrange: two near-simultaneous retry calls (e.g. two admins clicking "Retry" on the
        // same Failed payout) both read the same row and both pass the initial in-memory guard.
        // The conditional Failed -> Processing update backing the losing caller's write affects
        // zero rows, which EF Core surfaces as DbUpdateConcurrencyException on SaveChangesAsync.
        var payout = CreateFailedPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateConcurrencyException());
        var command = new RetryFailedPayoutCommand(payout.Id, null);

        // Act
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<PayoutProcessedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ExceptionDuringRetrySettlement_TransitionsToFailedAndReturnsFailure()
    {
        // Arrange: the retry's Failed -> Processing claim succeeds (1st SaveChangesAsync call),
        // but the Processing -> Paid save (2nd call) throws again -- a retry can itself fail.
        // The handler must persist Failed again (3rd call) rather than leaving it at Processing.
        var payout = CreateFailedPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var callCount = 0;
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                if (callCount == 2)
                    throw new InvalidOperationException("simulated Stripe/DB failure on retry");
                return Task.FromResult(1);
            });
        var command = new RetryFailedPayoutCommand(payout.Id, null);

        // Act
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        payout.Status.Should().Be(PayoutStatus.Failed);
        callCount.Should().Be(3);
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<PayoutProcessedEvent>(), Arg.Any<CancellationToken>());
    }
}
