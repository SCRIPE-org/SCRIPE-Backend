using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Enums;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Events;
using Marketplace.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Marketplace.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="ProcessPayoutCommand"/>'s <see cref="ProcessPayoutCommand.StripeTransferId"/> alias
/// -- the FLS write-path Tier 2 rollout's Wave 4 target for the "appfinancials" resource (see
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>).
///
/// Every test wires the REAL <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the REAL <see cref="ProcessPayoutCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// the payout genuinely never left Pending, not merely that some other layer returned an error.
/// </summary>
public sealed class ProcessPayoutFieldRestrictionTests
{
    private readonly IDeveloperPayoutRepository _payoutRepo =
        Substitute.For<IDeveloperPayoutRepository>();
    private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly IDomainEventPublisher _eventPublisher =
        Substitute.For<IDomainEventPublisher>();
    private readonly ILogger<ProcessPayoutCommandHandler> _logger = Substitute.For<
        ILogger<ProcessPayoutCommandHandler>
    >();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly ProcessPayoutCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        ProcessPayoutCommand,
        Result<bool>
    > _behavior;

    public ProcessPayoutFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _handler = new ProcessPayoutCommandHandler(_payoutRepo, _uow, _eventPublisher, _logger);
        _behavior = new FieldRestrictionEnforcementBehavior<ProcessPayoutCommand, Result<bool>>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private static DeveloperPayout CreatePendingPayout() =>
        new()
        {
            Id = Guid.NewGuid(),
            DeveloperProfileId = Guid.NewGuid(),
            Amount = 100m,
            Currency = "USD",
            PeriodStart = DateTime.UtcNow.AddMonths(-1),
            PeriodEnd = DateTime.UtcNow,
            Status = PayoutStatus.Pending,
        };

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result<bool>> RunThroughBehavior(ProcessPayoutCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (a) StripeTransferId restricted on "appfinancials", real value sent -> Forbidden, payout
    // left Pending, no SaveChanges at all -- the handler never runs, so it never even claims the
    // payout to Processing.
    [Fact]
    public async Task Handle_StripeTransferIdRestricted_RealValueSent_ReturnsForbidden_AndLeavesPayoutUnchanged()
    {
        SetRestrictedFields("appfinancials", "StripeTransferId");
        var payout = CreatePendingPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var command = new ProcessPayoutCommand(payout.Id, "tr_attacker_supplied");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("tr_attacker_supplied");
        error.Message.Should().NotContain("StripeTransferId");
        payout.Status.Should().Be(PayoutStatus.Pending);
        payout.StripeTransferId.Should().BeEmpty();
        _payoutRepo.DidNotReceive().Update(Arg.Any<DeveloperPayout>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<PayoutProcessedEvent>(), Arg.Any<CancellationToken>());
    }

    // (b) Nothing restricted on "appfinancials" -> unchanged behavior, payout processed normally.
    [Fact]
    public async Task Handle_NothingRestricted_RealValueSent_ProcessesPayoutNormally()
    {
        SetRestrictedFields(
            "appfinancials" /* nothing restricted */
        );
        var payout = CreatePendingPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var command = new ProcessPayoutCommand(payout.Id, "tr_real_123");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        payout.Status.Should().Be(PayoutStatus.Paid);
        payout.StripeTransferId.Should().Be("tr_real_123");
        await _uow.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough. Guards
    // against a resource-key typo silently gating this handler.
    [Fact]
    public async Task Handle_StripeTransferIdRestrictedOnUnrelatedResource_PassesThrough()
    {
        SetRestrictedFields("someotherresource", "StripeTransferId");
        SetRestrictedFields(
            "appfinancials" /* nothing restricted for the real resource key */
        );
        var payout = CreatePendingPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var command = new ProcessPayoutCommand(payout.Id, "tr_real_456");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        payout.Status.Should().Be(PayoutStatus.Paid);
        payout.StripeTransferId.Should().Be("tr_real_456");
        await _uow.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) StripeTransferId restricted, request omits it (ExternalReference == null, the normal
    // "not attaching a reference this time" case) -> passthrough, no rejection. Proves the
    // mechanism does not false-positive on ordinary omission, and that
    // PayoutSettlementExecutor's own `!string.IsNullOrWhiteSpace` guard is untouched.
    [Fact]
    public async Task Handle_StripeTransferIdRestricted_RequestOmitsExternalReference_PassesThrough()
    {
        SetRestrictedFields("appfinancials", "StripeTransferId");
        var payout = CreatePendingPayout();
        _payoutRepo.GetByIdAsync(payout.Id, Arg.Any<CancellationToken>()).Returns(payout);
        var command = new ProcessPayoutCommand(payout.Id, null);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        payout.Status.Should().Be(PayoutStatus.Paid);
        payout.StripeTransferId.Should().BeEmpty();
        await _uow.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
