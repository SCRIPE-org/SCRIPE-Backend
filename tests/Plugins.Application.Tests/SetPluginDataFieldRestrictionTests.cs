using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Application.Commands.PluginDataStore;
using Plugins.Domain.Entities;
using Plugins.Domain.Interfaces;
using TestCommon.Helpers;
using Xunit;

namespace Plugins.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="SetPluginDataCommand"/> (FLS write-path Tier 2 rollout, Wave 4 --
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>). Resource key
/// "plugindatastore" -- own controller (<c>PluginDataStoreController</c>), not shared with the
/// "plugincatalog" surface.
///
/// Every test here wires the real behavior in front of the real
/// <see cref="SetPluginDataCommandHandler.Handle"/> as the pipeline's <c>next</c> delegate. Only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own infra dependencies are mocked,
/// so a rejection here means the handler genuinely never ran and the stored value genuinely
/// never changed.
/// </summary>
public sealed class SetPluginDataFieldRestrictionTests
{
    private readonly IPluginInstallationRepository _installationRepo =
        Substitute.For<IPluginInstallationRepository>();
    private readonly IPluginDataStoreRepository _dataStoreRepo =
        Substitute.For<IPluginDataStoreRepository>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IPluginsUnitOfWork _uow = Substitute.For<IPluginsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly SetPluginDataCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<SetPluginDataCommand, Result> _behavior;
    private readonly PluginDataStore _entry;

    private readonly Guid _installationId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private const string Namespace = "ns";
    private const string Key = "key";
    private const string OriginalValueJson = "{\"secret\":\"original\"}";

    public SetPluginDataFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginInstallation
                {
                    Id = _installationId,
                    TenantId = _tenantId,
                    Status = Plugins.Domain.Enums.InstallationStatus.Active,
                    PermissionGrants =
                    [
                        new PluginPermissionGrant
                        {
                            Id = Guid.NewGuid(),
                            PluginInstallationId = _installationId,
                            TenantId = _tenantId,
                            Permission = PluginRuntimePermissions.DataStoreWrite,
                            GrantedByUserId = Guid.NewGuid(),
                        },
                    ],
                }
            );

        _entry = new PluginDataStore
        {
            Id = Guid.NewGuid(),
            PluginInstallationId = _installationId,
            TenantId = _tenantId,
            Namespace = Namespace,
            Key = Key,
            ValueJson = OriginalValueJson,
            ValueSizeBytes = OriginalValueJson.Length,
        };
        _dataStoreRepo
            .GetAsync(_installationId, Namespace, Key, Arg.Any<CancellationToken>())
            .Returns(_entry);

        _featureChecker
            .GetLimitAsync(_tenantId, "Plugins.DataStoreSizeBytes", Arg.Any<CancellationToken>())
            .Returns(-1); // unlimited, skips the quota check entirely

        _handler = new SetPluginDataCommandHandler(
            _installationRepo,
            _dataStoreRepo,
            _featureChecker,
            _uow
        );

        _behavior = new FieldRestrictionEnforcementBehavior<SetPluginDataCommand, Result>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private void SetRestrictedFields(params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("plugindatastore", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private void SetRestrictedFieldsForOtherResource(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private SetPluginDataCommand MakeCommand(string valueJson) =>
        new(_installationId, _tenantId, Namespace, Key, valueJson, _installationId);

    private Task<Result> RunThroughBehavior(SetPluginDataCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (a) ValueJson NOT restricted, real value sent -> unchanged behavior, upsert succeeds.
    [Fact]
    public async Task Handle_ValueJsonNotRestricted_RealValueSent_UpdatesEntry()
    {
        SetRestrictedFields(); // nothing restricted for "plugindatastore"

        var command = MakeCommand("{\"secret\":\"new\"}");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entry.ValueJson.Should().Be("{\"secret\":\"new\"}");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) ValueJson restricted, real value sent -> Forbidden, entry left unchanged, no save.
    [Fact]
    public async Task Handle_ValueJsonRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntryUnchanged()
    {
        SetRestrictedFields("ValueJson");

        var command = MakeCommand("{\"secret\":\"attacker\"}");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker");
        error.Message.Should().NotContain("ValueJson");
        _entry.ValueJson.Should().Be(OriginalValueJson);
        _dataStoreRepo.DidNotReceive().Update(Arg.Any<PluginDataStore>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) ValueJson restricted on a DIFFERENT resource key ("plugincatalog", not
    // "plugindatastore") -> unaffected passthrough. Proves the enforcement resolves restricted
    // fields for THIS command's own resource key only.
    [Fact]
    public async Task Handle_ValueJsonRestrictedOnDifferentResource_PassesThrough_AndUpdatesEntry()
    {
        SetRestrictedFields(); // "plugindatastore" itself has no restriction configured
        SetRestrictedFieldsForOtherResource("plugincatalog", "ValueJson");

        var command = MakeCommand("{\"secret\":\"new\"}");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entry.ValueJson.Should().Be("{\"secret\":\"new\"}");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
