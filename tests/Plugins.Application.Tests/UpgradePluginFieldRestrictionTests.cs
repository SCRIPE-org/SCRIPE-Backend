using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Application.Commands.UpgradePlugin;
using Plugins.Domain.Entities;
using Plugins.Domain.Events;
using Plugins.Domain.Interfaces;
using TestCommon.Helpers;
using Xunit;

namespace Plugins.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpgradePluginCommand"/> (FLS write-path Tier 2 rollout, Wave 4 --
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>). Resource key
/// "plugincatalog" is shared with <c>UpdatePluginDefinitionCommand</c> and
/// <c>UpdatePluginSettingsCommand</c>. Restriction candidate is
/// <see cref="UpgradePluginCommand.NewVersionId"/> -- a weak signal (a version pointer, not
/// personal/financial data) wired for structural consistency with the shared resource key.
///
/// Every test here wires the real behavior in front of the real
/// <see cref="UpgradePluginCommandHandler.Handle"/> as the pipeline's <c>next</c> delegate. Only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own infra dependencies are mocked,
/// so a rejection here means the handler genuinely never ran and the installation's version
/// pointer genuinely never changed.
/// </summary>
public sealed class UpgradePluginFieldRestrictionTests
{
    private readonly IPluginInstallationRepository _installationRepo =
        Substitute.For<IPluginInstallationRepository>();
    private readonly IPluginVersionRepository _versionRepo =
        Substitute.For<IPluginVersionRepository>();
    private readonly IPluginsUnitOfWork _uow = Substitute.For<IPluginsUnitOfWork>();
    private readonly IDomainEventPublisher _eventPublisher =
        Substitute.For<IDomainEventPublisher>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpgradePluginCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpgradePluginCommand, Result> _behavior;
    private readonly PluginInstallation _installation;

    private readonly Guid _pluginDefinitionId = Guid.NewGuid();
    private readonly Guid _installationId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _originalVersionId = Guid.NewGuid();
    private readonly Guid _newVersionId = Guid.NewGuid();

    public UpgradePluginFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _installation = new PluginInstallation
        {
            Id = _installationId,
            TenantId = _tenantId,
            PluginDefinitionId = _pluginDefinitionId,
            PluginVersionId = _originalVersionId,
        };
        _installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(_installation);

        _versionRepo
            .GetByIdAsync(_newVersionId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginVersion { Id = _newVersionId, PluginDefinitionId = _pluginDefinitionId }
            );

        _handler = new UpgradePluginCommandHandler(
            _installationRepo,
            _versionRepo,
            _uow,
            _eventPublisher
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpgradePluginCommand, Result>(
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

    private UpgradePluginCommand MakeCommand() => new(_installationId, _tenantId, _newVersionId);

    private Task<Result> RunThroughBehavior(UpgradePluginCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (a) NewVersionId NOT restricted, real value sent -> unchanged behavior, upgrade succeeds.
    [Fact]
    public async Task Handle_NewVersionIdNotRestricted_RealValueSent_UpgradesInstallation()
    {
        SetRestrictedFields(); // nothing restricted for "plugincatalog"

        var result = await RunThroughBehavior(MakeCommand());

        result.ShouldBeSuccess();
        _installation.PluginVersionId.Should().Be(_newVersionId);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .Received(1)
            .PublishAsync(Arg.Any<PluginVersionUpgradedEvent>(), Arg.Any<CancellationToken>());
    }

    // (b) NewVersionId restricted, real value sent -> Forbidden, installation left unchanged, no save.
    [Fact]
    public async Task Handle_NewVersionIdRestricted_RealValueSent_ReturnsForbidden_AndLeavesInstallationUnchanged()
    {
        SetRestrictedFields("NewVersionId");

        var result = await RunThroughBehavior(MakeCommand());

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("NewVersionId");
        _installation.PluginVersionId.Should().Be(_originalVersionId);
        _installationRepo.DidNotReceive().Update(Arg.Any<PluginInstallation>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<PluginVersionUpgradedEvent>(), Arg.Any<CancellationToken>());
    }

    // (c) NewVersionId restricted on a DIFFERENT resource key ("plugindatastore", not
    // "plugincatalog") -> unaffected passthrough. Proves the enforcement resolves restricted
    // fields for THIS command's own resource key only.
    [Fact]
    public async Task Handle_NewVersionIdRestrictedOnDifferentResource_PassesThrough_AndUpgradesInstallation()
    {
        SetRestrictedFields(); // "plugincatalog" itself has no restriction configured
        SetRestrictedFieldsForOtherResource("plugindatastore", "NewVersionId");

        var result = await RunThroughBehavior(MakeCommand());

        result.ShouldBeSuccess();
        _installation.PluginVersionId.Should().Be(_newVersionId);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
