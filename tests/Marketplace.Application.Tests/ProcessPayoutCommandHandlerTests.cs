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
/// Covers the Pending -> Processing -> Paid payout state machine in
/// <see cref="ProcessPayoutCommandHandler"/>, the DB-level concurrency guard that closes
/// the double-processing race (two near-simultaneous callers claiming the same Pending
/// payout), and the Failed transition on processing errors.
/// </summary>
public sealed class ProcessPayoutCommandHandlerTests
{
    private readonly IDeveloperPayoutRepository _payoutRepo =
        Substitute.For<IDeveloperPayoutRepository>();
    private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly IDomainEventPublisher _eventPublisher =
        Substitute.For<IDomainEventPublisher>();
    private readonly ILogger<ProcessPayoutCommandHandler> _logger = Substitute.For<
        ILogger<ProcessPayoutCommandHandler>
    >();

    private ProcessPayoutCommandHandler CreateHandler() =>
        new(_payoutRepo, _uow, _eventPublisher, _logger);

    private static DeveloperPayout CreatePendingPayout(Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            DeveloperProfileId = Guid.NewGuid(),
            Amount = 100m,
            Currency = "USD",
            PeriodStart = DateTime.UtcNow.AddMonths(-1),
            PeriodEnd = DateTime.UtcNow,
            Status = PayoutStatus.Pending,
        };

    /// <summary>
    /// Stand-in for Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException. The handler
    /// intentionally matches on ex.GetType().Name (not a compile-time catch on the real EF Core
    /// type) because the Application layer must not take a dependency on EF Core. Giving this
    /// test double the identical simple name exercises that exact matching path without pulling
    /// EF Core into the Application test project.
    /// </summary>
    private sealed class DbUpdateConcurrencyException : Exception { }

    [Fact]
    public async Task Handle_PendingPayout_TransitionsToPaidAndPublishesEvent()
    {
        // Arrange
        var payout = CreatePendingPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var command = new ProcessPayoutCommand(payout.Id, "tr_external_123");

        // Act
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        payout.Status.Should().Be(PayoutStatus.Paid);
        payout.StripeTransferId.Should().Be("tr_external_123");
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
    [InlineData(PayoutStatus.Processing)]
    [InlineData(PayoutStatus.Paid)]
    [InlineData(PayoutStatus.Failed)]
    public async Task Handle_NonPendingPayout_RejectedByInitialGuard(PayoutStatus status)
    {
        // Arrange: existing behavior -- a payout already past Pending must be rejected
        // up front, regardless of the new concurrency mechanism further down.
        var payout = CreatePendingPayout();
        payout.Status = status;
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var command = new ProcessPayoutCommand(payout.Id, null);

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
        var command = new ProcessPayoutCommand(missingId, null);

        // Act
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConcurrentClaim_RejectsSecondCallerAndDoesNotProceedToPaid()
    {
        // Arrange: two near-simultaneous Handle() calls both read the same Pending payout
        // and both pass the initial in-memory guard. The conditional Pending -> Processing
        // update backing the losing caller's write affects zero rows, which EF Core surfaces
        // as DbUpdateConcurrencyException on SaveChangesAsync -- this simulates that loss.
        var payout = CreatePendingPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateConcurrencyException());
        var command = new ProcessPayoutCommand(payout.Id, null);

        // Act
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        // Only the losing Pending -> Processing save was attempted; the handler must not
        // proceed to the Paid transition or publish the event after losing the race.
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<PayoutProcessedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ExceptionDuringProcessingToPaid_TransitionsToFailedAndReturnsFailure()
    {
        // Arrange: the Pending -> Processing claim succeeds (1st SaveChangesAsync call), but
        // the Processing -> Paid save (2nd call) throws -- simulating a transient DB error, a
        // timeout, or a future failed Stripe call. The handler must persist Failed (3rd call)
        // instead of leaving the payout stuck at Processing, and must not throw or publish.
        var payout = CreatePendingPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var callCount = 0;
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                if (callCount == 2)
                    throw new InvalidOperationException("simulated Stripe/DB failure");
                return Task.FromResult(1);
            });
        var command = new ProcessPayoutCommand(payout.Id, null);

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

    [Fact]
    public async Task Handle_DoubleFaultDuringFailedPersist_ReturnsFailureWithoutThrowing()
    {
        // Arrange: the Pending -> Processing claim succeeds (1st SaveChangesAsync call), the
        // Processing -> Paid save throws (2nd call, simulating a transient DB error), and then
        // the fallback Failed-status persist *also* throws (3rd call, e.g. a second transient
        // error immediately following the first). Before this fix, the 3rd exception was
        // uncaught and propagated out of Handle() -- the payout would remain DB-committed at
        // Processing with no application-level recovery, silently reproducing the original
        // stuck-Processing bug in a double-fault scenario. The handler must now catch this,
        // log it, and return a Result.Failure instead of throwing.
        var payout = CreatePendingPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var callCount = 0;
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                if (callCount == 2)
                    throw new InvalidOperationException("simulated Stripe/DB failure");
                if (callCount == 3)
                    throw new InvalidOperationException(
                        "simulated second, unrelated DB failure while persisting Failed"
                    );
                return Task.FromResult(1);
            });
        var command = new ProcessPayoutCommand(payout.Id, null);

        // Act: if the double fault were still uncaught, this await would throw
        // InvalidOperationException out of the test instead of returning a Result.
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert: must not throw -- the double fault is caught and converted to a Result.Failure.
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Failure);
        // The in-memory object was already moved to Failed before the failed persist attempt;
        // the DB row itself remains at Processing (the save that would have committed Failed is
        // exactly what threw), which is why this scenario requires manual reconciliation rather
        // than being silently treated as a normal Failed payout.
        payout.Status.Should().Be(PayoutStatus.Failed);
        callCount.Should().Be(3);
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<PayoutProcessedEvent>(), Arg.Any<CancellationToken>());
    }
}
