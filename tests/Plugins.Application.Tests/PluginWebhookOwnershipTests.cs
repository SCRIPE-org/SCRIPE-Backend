using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using NSubstitute;
using Plugins.Application.Abstractions;
// SubscribePluginWebhookCommand(Handler)/UnsubscribePluginWebhookCommand(Handler) live under
// Commands/WebhookSubscription/ on disk but declare `namespace Plugins.Application.Commands.PluginDataStore`
// (pre-existing, matches the controller's own using directive -- not introduced by this change).
using Plugins.Application.Commands.PluginDataStore;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;
using Xunit;

namespace Plugins.Application.Tests;

/// <summary>
/// Same installation-identity gap as PluginDataStoreOwnershipTests, applied to the webhook
/// subscription endpoints. SubscribePluginWebhookCommandHandler previously checked only
/// tenant ownership of the target installation; UnsubscribePluginWebhookCommandHandler
/// additionally distinguished "no such subscription" (NotFound) from "exists, wrong tenant"
/// (Forbidden) -- the only handler in the module that didn't collapse the two into an
/// identical response, and the only one with no installation-identity check at all (it
/// never even received an InstallationId to compare against).
/// </summary>
public sealed class PluginWebhookOwnershipTests
{
    private readonly IPluginInstallationRepository _installationRepo =
        Substitute.For<IPluginInstallationRepository>();
    private readonly IPluginWebhookSubscriptionRepository _subscriptionRepo =
        Substitute.For<IPluginWebhookSubscriptionRepository>();
    private readonly IPluginsUnitOfWork _uow = Substitute.For<IPluginsUnitOfWork>();

    // ── SubscribePluginWebhookCommandHandler ────────────────────────────────────

    [Fact]
    public async Task Subscribe_ShouldReturnNotFound_WhenCallerInstallationIdDoesNotMatchTarget()
    {
        var tenantId = Guid.NewGuid();
        var targetInstallationId = Guid.NewGuid();
        var attackerInstallationId = Guid.NewGuid();

        _installationRepo
            .GetByIdAsync(targetInstallationId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginInstallation
                {
                    Id = targetInstallationId,
                    TenantId = tenantId,
                    Status = InstallationStatus.Active,
                }
            );

        var handler = new SubscribePluginWebhookCommandHandler(
            _installationRepo,
            _subscriptionRepo,
            _uow
        );
        var command = new SubscribePluginWebhookCommand(
            targetInstallationId,
            tenantId,
            "some.event",
            "https://example.com/hook",
            attackerInstallationId
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");
        await _subscriptionRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Subscribe_ShouldSucceed_WhenCallerInstallationIdMatchesTarget()
    {
        var tenantId = Guid.NewGuid();
        var installationId = Guid.NewGuid();

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginInstallation
                {
                    Id = installationId,
                    TenantId = tenantId,
                    Status = InstallationStatus.Active,
                    PermissionGrants =
                    [
                        new PluginPermissionGrant
                        {
                            Id = Guid.NewGuid(),
                            PluginInstallationId = installationId,
                            TenantId = tenantId,
                            Permission = PluginRuntimePermissions.WebhooksSubscribe,
                            GrantedByUserId = Guid.NewGuid(),
                        },
                    ],
                }
            );

        var handler = new SubscribePluginWebhookCommandHandler(
            _installationRepo,
            _subscriptionRepo,
            _uow
        );
        var command = new SubscribePluginWebhookCommand(
            installationId,
            tenantId,
            "some.event",
            "https://example.com/hook",
            installationId
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _subscriptionRepo
            .Received(1)
            .AddAsync(Arg.Any<PluginWebhookSubscription>(), Arg.Any<CancellationToken>());
    }

    // ── UnsubscribePluginWebhookCommandHandler ──────────────────────────────────

    [Fact]
    public async Task Unsubscribe_ShouldReturnNotFound_WhenCallerInstallationIdDoesNotMatchTarget_EvenWithinSameTenant()
    {
        var tenantId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        var ownerInstallationId = Guid.NewGuid();
        var attackerInstallationId = Guid.NewGuid(); // different installation, same tenant

        _subscriptionRepo
            .GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginWebhookSubscription
                {
                    Id = subscriptionId,
                    PluginInstallationId = ownerInstallationId,
                    TenantId = tenantId,
                    EventType = "some.event",
                    CallbackUrl = "https://example.com/hook",
                }
            );

        var handler = new UnsubscribePluginWebhookCommandHandler(
            _subscriptionRepo,
            _installationRepo,
            _uow
        );
        var command = new UnsubscribePluginWebhookCommand(
            subscriptionId,
            tenantId,
            attackerInstallationId
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        // Must collapse to the identical NotFound used for "doesn't exist" -- not a
        // distinguishable Forbidden -- matching every other handler in this module.
        result.Error.Code.Should().Contain("NotFound");
        _subscriptionRepo.DidNotReceiveWithAnyArgs().Delete(default!);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unsubscribe_ShouldReturnNotFound_NotForbidden_WhenSubscriptionBelongsToAnotherTenant()
    {
        var callerTenantId = Guid.NewGuid();
        var ownerTenantId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        var installationId = Guid.NewGuid();

        _subscriptionRepo
            .GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginWebhookSubscription
                {
                    Id = subscriptionId,
                    PluginInstallationId = installationId,
                    TenantId = ownerTenantId,
                    EventType = "some.event",
                    CallbackUrl = "https://example.com/hook",
                }
            );

        var handler = new UnsubscribePluginWebhookCommandHandler(
            _subscriptionRepo,
            _installationRepo,
            _uow
        );
        var command = new UnsubscribePluginWebhookCommand(
            subscriptionId,
            callerTenantId,
            installationId
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");
        result.Error.Code.Should().NotContain("Forbidden");
    }

    [Fact]
    public async Task Unsubscribe_ShouldSucceed_WhenTenantAndCallerInstallationBothMatch()
    {
        var tenantId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        var installationId = Guid.NewGuid();

        var subscription = new PluginWebhookSubscription
        {
            Id = subscriptionId,
            PluginInstallationId = installationId,
            TenantId = tenantId,
            EventType = "some.event",
            CallbackUrl = "https://example.com/hook",
        };

        _subscriptionRepo
            .GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(subscription);
        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginInstallation
                {
                    Id = installationId,
                    TenantId = tenantId,
                    Status = InstallationStatus.Active,
                    PermissionGrants =
                    [
                        new PluginPermissionGrant
                        {
                            Id = Guid.NewGuid(),
                            PluginInstallationId = installationId,
                            TenantId = tenantId,
                            Permission = PluginRuntimePermissions.WebhooksSubscribe,
                            GrantedByUserId = Guid.NewGuid(),
                        },
                    ],
                }
            );

        var handler = new UnsubscribePluginWebhookCommandHandler(
            _subscriptionRepo,
            _installationRepo,
            _uow
        );
        var command = new UnsubscribePluginWebhookCommand(subscriptionId, tenantId, installationId);

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _subscriptionRepo.Received(1).Delete(subscription);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
