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
using Plugins.Application.Commands.UpdatePluginSettings;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;
using TestCommon.Helpers;
using Xunit;

namespace Plugins.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdatePluginSettingsCommand"/> (FLS write-path Tier 2 rollout, Wave 4 --
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>). Resource key
/// "plugincatalog" is shared with <c>UpdatePluginDefinitionCommand</c> and
/// <c>UpgradePluginCommand</c>. <see cref="UpdatePluginSettingsCommand.SettingsJson"/> commonly
/// holds a tenant-admin's own third-party API keys for the installed plugin.
///
/// Every test here wires the real behavior in front of the real
/// <see cref="UpdatePluginSettingsCommandHandler.Handle"/> as the pipeline's <c>next</c>
/// delegate. Only <see cref="IRestrictedFieldsResolver"/> and the handler's own infra
/// dependencies are mocked, so a rejection here means the handler genuinely never ran and the
/// domain entity genuinely never changed.
/// </summary>
public sealed class UpdatePluginSettingsFieldRestrictionTests
{
    private readonly IPluginInstallationRepository _installationRepo =
        Substitute.For<IPluginInstallationRepository>();
    private readonly IPluginsUnitOfWork _uow = Substitute.For<IPluginsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdatePluginSettingsCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdatePluginSettingsCommand,
        Result
    > _behavior;
    private readonly PluginInstallation _installation;

    private readonly Guid _installationId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private const string OriginalSettingsJson = "{\"apiKey\":\"original-secret\"}";

    public UpdatePluginSettingsFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _installation = new PluginInstallation
        {
            Id = _installationId,
            TenantId = _tenantId,
            Status = InstallationStatus.Active,
            SettingsJson = OriginalSettingsJson,
        };
        _installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(_installation);

        _handler = new UpdatePluginSettingsCommandHandler(_installationRepo, _uow);

        _behavior = new FieldRestrictionEnforcementBehavior<UpdatePluginSettingsCommand, Result>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private void SetRestrictedFields(params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("plugincatalog", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private void SetRestrictedFieldsForOtherResource(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdatePluginSettingsCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (a) SettingsJson NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_SettingsJsonNotRestricted_RealValueSent_UpdatesSettings()
    {
        SetRestrictedFields(); // nothing restricted for "plugincatalog"

        var command = new UpdatePluginSettingsCommand(
            _installationId,
            _tenantId,
            "{\"apiKey\":\"new-secret\"}"
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _installation.SettingsJson.Should().Be("{\"apiKey\":\"new-secret\"}");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) SettingsJson restricted, real value sent -> Forbidden, entity left unchanged, no save.
    [Fact]
    public async Task Handle_SettingsJsonRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("SettingsJson");

        var command = new UpdatePluginSettingsCommand(
            _installationId,
            _tenantId,
            "{\"apiKey\":\"attacker-secret\"}"
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker-secret");
        error.Message.Should().NotContain("SettingsJson");
        _installation.SettingsJson.Should().Be(OriginalSettingsJson);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) SettingsJson restricted on a DIFFERENT resource key ("plugindatastore", not
    // "plugincatalog") -> unaffected passthrough. Proves the enforcement resolves restricted
    // fields for THIS command's own resource key only.
    [Fact]
    public async Task Handle_SettingsJsonRestrictedOnDifferentResource_PassesThrough_AndUpdatesSettings()
    {
        SetRestrictedFields(); // "plugincatalog" itself has no restriction configured
        SetRestrictedFieldsForOtherResource("plugindatastore", "SettingsJson");

        var command = new UpdatePluginSettingsCommand(
            _installationId,
            _tenantId,
            "{\"apiKey\":\"new-secret\"}"
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _installation.SettingsJson.Should().Be("{\"apiKey\":\"new-secret\"}");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
