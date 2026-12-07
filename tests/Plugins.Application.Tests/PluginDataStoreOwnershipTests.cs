using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Common;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Application.Commands.PluginDataStore;
using Plugins.Application.Queries;
using Plugins.Domain.Entities;
using Plugins.Domain.Interfaces;
using Xunit;

namespace Plugins.Application.Tests;

/// <summary>
/// PluginDataStoreController/PluginWebhookController are called by Tier 2 plugin servers
/// using a plugin-scoped JWT whose subject claim (and therefore ICurrentUser.Id) is the
/// calling installation's own ID. Every handler here previously checked only
/// `installation.TenantId == request.TenantId` -- never that the caller's own installation
/// identity matched the installation it was targeting. That meant a plugin token issued to
/// installation A could read/write installation B's data store as long as both belonged to
/// the same tenant (and, since [UserOnly] maps to nothing more than "admin=false", an
/// ordinary non-admin tenant user's JWT could reach these same endpoints too -- for such a
/// caller CallerInstallationId is their own user ID, which can never legitimately match an
/// installation ID, so the same fix also closes that door).
///
/// These tests lock in the fix: CallerInstallationId must equal the target InstallationId.
/// </summary>
public sealed class PluginDataStoreOwnershipTests
{
    private readonly IPluginInstallationRepository _installationRepo =
        Substitute.For<IPluginInstallationRepository>();
    private readonly IPluginDataStoreRepository _dataStoreRepo =
        Substitute.For<IPluginDataStoreRepository>();
    private readonly IPluginsUnitOfWork _uow = Substitute.For<IPluginsUnitOfWork>();

    private static PluginInstallation MakeInstallation(
        Guid id,
        Guid tenantId,
        params string[] permissions
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            Status = Plugins.Domain.Enums.InstallationStatus.Active,
            PermissionGrants = permissions
                .Select(p => new PluginPermissionGrant
                {
                    Id = Guid.NewGuid(),
                    PluginInstallationId = id,
                    TenantId = tenantId,
                    Permission = p,
                    GrantedByUserId = Guid.NewGuid(),
                })
                .ToList(),
        };

    // ── SetPluginDataCommandHandler ─────────────────────────────────────────────

    [Fact]
    public async Task Set_ShouldReturnNotFound_WhenCallerInstallationIdDoesNotMatchTarget_EvenWithinSameTenant()
    {
        var tenantId = Guid.NewGuid();
        var targetInstallationId = Guid.NewGuid();
        var attackerInstallationId = Guid.NewGuid(); // different installation, same tenant

        _installationRepo
            .GetByIdAsync(targetInstallationId, Arg.Any<CancellationToken>())
            .Returns(MakeInstallation(targetInstallationId, tenantId));

        var featureChecker = Substitute.For<Core.Application.Abstractions.IFeatureChecker>();
        var handler = new SetPluginDataCommandHandler(
            _installationRepo,
            _dataStoreRepo,
            featureChecker,
            _uow
        );

        var command = new SetPluginDataCommand(
            targetInstallationId,
            tenantId,
            "ns",
            "key",
            "{}",
            attackerInstallationId
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");
        _dataStoreRepo.DidNotReceiveWithAnyArgs().Update(default!);
        await _dataStoreRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Set_ShouldSucceed_WhenCallerInstallationIdMatchesTarget()
    {
        var tenantId = Guid.NewGuid();
        var installationId = Guid.NewGuid();

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(
                MakeInstallation(installationId, tenantId, PluginRuntimePermissions.DataStoreWrite)
            );
        _dataStoreRepo
            .GetAsync(installationId, "ns", "key", Arg.Any<CancellationToken>())
            .Returns((PluginDataStore?)null);

        var featureChecker = Substitute.For<Core.Application.Abstractions.IFeatureChecker>();
        featureChecker
            .GetLimitAsync(tenantId, "Plugins.DataStoreSizeBytes", Arg.Any<CancellationToken>())
            .Returns(-1);

        var handler = new SetPluginDataCommandHandler(
            _installationRepo,
            _dataStoreRepo,
            featureChecker,
            _uow
        );
        var command = new SetPluginDataCommand(
            installationId,
            tenantId,
            "ns",
            "key",
            "{}",
            installationId
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _dataStoreRepo
            .Received(1)
            .AddAsync(Arg.Any<PluginDataStore>(), Arg.Any<CancellationToken>());
    }

    // ── DeletePluginDataCommandHandler ──────────────────────────────────────────

    [Fact]
    public async Task Delete_ShouldReturnNotFound_WhenCallerInstallationIdDoesNotMatchTarget()
    {
        var tenantId = Guid.NewGuid();
        var targetInstallationId = Guid.NewGuid();
        var attackerInstallationId = Guid.NewGuid();

        _installationRepo
            .GetByIdAsync(targetInstallationId, Arg.Any<CancellationToken>())
            .Returns(MakeInstallation(targetInstallationId, tenantId));

        var handler = new DeletePluginDataCommandHandler(_installationRepo, _dataStoreRepo, _uow);
        var command = new DeletePluginDataCommand(
            targetInstallationId,
            tenantId,
            "ns",
            "key",
            attackerInstallationId
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");
        await _dataStoreRepo
            .DidNotReceiveWithAnyArgs()
            .DeleteAsync(default, default!, default!, default);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_ShouldSucceed_WhenCallerInstallationIdMatchesTarget()
    {
        var tenantId = Guid.NewGuid();
        var installationId = Guid.NewGuid();

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(
                MakeInstallation(installationId, tenantId, PluginRuntimePermissions.DataStoreWrite)
            );

        var handler = new DeletePluginDataCommandHandler(_installationRepo, _dataStoreRepo, _uow);
        var command = new DeletePluginDataCommand(
            installationId,
            tenantId,
            "ns",
            "key",
            installationId
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _dataStoreRepo
            .Received(1)
            .DeleteAsync(installationId, "ns", "key", Arg.Any<CancellationToken>());
    }

    // ── GetPluginDataStoreQueryHandler (List) ───────────────────────────────────

    [Fact]
    public async Task List_ShouldReturnNotFound_WhenCallerInstallationIdDoesNotMatchTarget_WithoutQueryingRepository()
    {
        var tenantId = Guid.NewGuid();
        var targetInstallationId = Guid.NewGuid();
        var attackerInstallationId = Guid.NewGuid();

        var idEncryption = Substitute.For<Core.Application.Abstractions.IIdEncryptionService>();
        var handler = new GetPluginDataStoreQueryHandler(
            _installationRepo,
            _dataStoreRepo,
            idEncryption
        );
        var query = new GetPluginDataStoreQuery(
            targetInstallationId,
            tenantId,
            "ns",
            1,
            100,
            attackerInstallationId
        );

        var result = await handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");
        // The ownership mismatch is rejected before any DB round-trip.
        await _installationRepo
            .DidNotReceiveWithAnyArgs()
            .ExistsForTenantAsync(default, default, default);
    }

    [Fact]
    public async Task List_ShouldSucceed_WhenCallerInstallationIdMatchesTarget()
    {
        var tenantId = Guid.NewGuid();
        var installationId = Guid.NewGuid();

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(
                MakeInstallation(installationId, tenantId, PluginRuntimePermissions.DataStoreRead)
            );
        _dataStoreRepo
            .GetByNamespaceAsync(installationId, "ns", 1, 100, Arg.Any<CancellationToken>())
            .Returns(new System.Collections.Generic.List<PluginDataStore>());

        var idEncryption = Substitute.For<Core.Application.Abstractions.IIdEncryptionService>();
        var handler = new GetPluginDataStoreQueryHandler(
            _installationRepo,
            _dataStoreRepo,
            idEncryption
        );
        var query = new GetPluginDataStoreQuery(
            installationId,
            tenantId,
            "ns",
            1,
            100,
            installationId
        );

        var result = await handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }
}
