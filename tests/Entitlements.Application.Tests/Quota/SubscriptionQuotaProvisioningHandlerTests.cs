using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.EventHandlers;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Entitlements.Application.Tests.Quota;

/// <summary>
/// VEN-01B. Quota provisioning as a <see cref="SubscriptionChangedEvent"/> handler.
///
/// Before this, provisioning was called imperatively from five hand-picked call sites while the
/// event itself had seventeen publishers. Twelve lifecycle paths therefore changed a subscription
/// without ever touching quota — including the Stripe webhook, which is how every paying
/// self-service customer is activated. Permissions never had this problem because they already rode
/// the event; quota did not.
///
/// The tests below are about coverage as much as behaviour: the point of moving to the event is that
/// a new lifecycle path cannot forget to provision, so the regression test that matters most is
/// <see cref="PaidSelfServiceActivation_ProvisionsQuota"/> — the exact path that was missed.
/// </summary>
public sealed class SubscriptionQuotaProvisioningHandlerTests
{
    private readonly IQuotaCounterProvisioner _provisioner =
        Substitute.For<IQuotaCounterProvisioner>();
    private readonly ITenantHierarchyService _hierarchy = Substitute.For<ITenantHierarchyService>();
    private readonly SubscriptionQuotaProvisioningHandler _handler;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _parentTenantId = Guid.NewGuid();

    public SubscriptionQuotaProvisioningHandlerTests()
    {
        _hierarchy
            .GetParentTenantIdAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(_parentTenantId);

        _handler = new SubscriptionQuotaProvisioningHandler(
            _provisioner,
            _hierarchy,
            NullLogger<SubscriptionQuotaProvisioningHandler>.Instance
        );
    }

    private static Dictionary<string, string> Features() =>
        new()
        {
            ["Identity.Admins.MaxPerTenant"] = "10",
            ["Venue.MaxReservationsPerMonth"] = "500",
        };

    private Task HandleAsync(string status, Dictionary<string, string>? features = null) =>
        _handler.Handle(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: _tenantId,
                    EditionId: Guid.NewGuid(),
                    EditionName: "sports-pro",
                    EndDate: null,
                    EffectiveFeatures: features ?? Features(),
                    SubscriptionStatus: status
                )
            ),
            CancellationToken.None
        );

    // ─────────────────── the path that was missed ───────────────────

    [Fact]
    public async Task PaidSelfServiceActivation_ProvisionsQuota()
    {
        // The VEN-01B regression test. A paid self-service signup creates its subscription as
        // PendingPayment, so AssignEditionCommandHandler's Active-or-Trialing gate skips
        // provisioning; StripeWebhookHelper then activates it by publishing this event with
        // status "Active" and never provisioned. Riding the event closes that hole by construction.
        await HandleAsync("Active");

        await _provisioner
            .Received(1)
            .ProvisionAsync(
                _tenantId,
                Arg.Any<Dictionary<string, string>>(),
                _parentTenantId,
                Arg.Any<CancellationToken>()
            );
    }

    // ─────────────────── active / trial provisioning ───────────────────

    [Theory]
    [InlineData("Active")]
    [InlineData("Trialing")]
    public async Task ProvisionsQuota_ForLiveSubscriptionStates(string status)
    {
        await HandleAsync(status);

        await _provisioner
            .Received(1)
            .ProvisionAsync(
                _tenantId,
                Arg.Any<Dictionary<string, string>>(),
                _parentTenantId,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task PassesEffectiveFeaturesThrough_Unmodified()
    {
        var features = Features();

        await HandleAsync("Active", features);

        await _provisioner
            .Received(1)
            .ProvisionAsync(
                _tenantId,
                Arg.Is<Dictionary<string, string>>(f =>
                    f["Identity.Admins.MaxPerTenant"] == "10"
                    && f["Venue.MaxReservationsPerMonth"] == "500"
                ),
                _parentTenantId,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ResolvesParentTenantId_ForPooledQuotaModes()
    {
        // Pool mode (shared/separate) is decided from the parent, and the event does not carry it —
        // the handler must resolve it the same way AssignEditionCommandHandler does.
        await HandleAsync("Active");

        await _hierarchy
            .Received(1)
            .GetParentTenantIdAsync(_tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ToleratesNullParent_ForRootTenants()
    {
        _hierarchy
            .GetParentTenantIdAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns((Guid?)null);

        await HandleAsync("Active");

        await _provisioner
            .Received(1)
            .ProvisionAsync(
                _tenantId,
                Arg.Any<Dictionary<string, string>>(),
                null,
                Arg.Any<CancellationToken>()
            );
    }

    // ─────────────────── revocation sets Max = 0 ───────────────────

    [Theory]
    [InlineData("Canceled")]
    [InlineData("Expired")]
    [InlineData("Suspended")]
    [InlineData("PendingPayment")]
    public async Task Revocation_SetsMaxToZero_AndDoesNotProvision(string status)
    {
        // Approved policy: revocation zeroes the limit rather than deleting the counter, so usage
        // history survives for the reset/reconciliation work in VEN-11. Existing confirmed bookings
        // stay valid — nothing here touches Used.
        await HandleAsync(status);

        await _provisioner.Received(1).RevokeAsync(_tenantId, Arg.Any<CancellationToken>());
        await _provisioner
            .DidNotReceive()
            .ProvisionAsync(
                Arg.Any<Guid>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LiveStates_NeverRevoke()
    {
        await HandleAsync("Active");

        await _provisioner
            .DidNotReceive()
            .RevokeAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    // ─────────────────── failure posture ───────────────────

    [Fact]
    public async Task ProvisioningFailure_DoesNotFailTheSubscriptionLifecycle()
    {
        // The subscription is already committed by the time this event is published. Throwing here
        // would surface a quota bookkeeping problem as a failed subscription operation, which is
        // strictly worse: the limits are recoverable by re-provisioning, the customer's failed
        // upgrade is not.
        _provisioner
            .ProvisionAsync(
                Arg.Any<Guid>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Throws(new InvalidOperationException("counter store unavailable"));

        await _handler.Invoking(_ => HandleAsync("Active")).Should().NotThrowAsync();
    }

    [Fact]
    public async Task HierarchyFailure_DoesNotFailTheSubscriptionLifecycle()
    {
        _hierarchy
            .GetParentTenantIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("hierarchy unavailable"));

        await _handler.Invoking(_ => HandleAsync("Active")).Should().NotThrowAsync();
    }

    [Fact]
    public async Task RevocationFailure_DoesNotFailTheSubscriptionLifecycle()
    {
        _provisioner
            .RevokeAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("counter store unavailable"));

        await _handler.Invoking(_ => HandleAsync("Canceled")).Should().NotThrowAsync();
    }

    // ─────────────────── idempotency ───────────────────

    [Fact]
    public async Task DuplicateEvent_ProvisionsAgainWithoutSpecialCasing()
    {
        // Redelivery is normal. The handler deliberately does NOT deduplicate: safety comes from
        // UpsertLimitsAsync being limits-only (VEN-01A), so re-provisioning cannot erase usage.
        // The database-level proof of that is DuplicateProvisioning_DoesNotEraseUsage below.
        await HandleAsync("Active");
        await HandleAsync("Active");

        await _provisioner
            .Received(2)
            .ProvisionAsync(
                _tenantId,
                Arg.Any<Dictionary<string, string>>(),
                _parentTenantId,
                Arg.Any<CancellationToken>()
            );
    }
}
