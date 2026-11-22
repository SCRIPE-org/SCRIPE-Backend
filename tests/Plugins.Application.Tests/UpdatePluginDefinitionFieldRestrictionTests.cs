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
using Plugins.Application.Commands.UpdatePluginDefinition;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;
using TestCommon.Helpers;
using Xunit;

namespace Plugins.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdatePluginDefinitionCommand"/> (FLS write-path Tier 2 rollout, Wave 4 --
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>). Resource key
/// "plugincatalog" is shared with <c>UpdatePluginSettingsCommand</c> and
/// <c>UpgradePluginCommand</c> -- all three surface through <c>PluginCatalogController</c>,
/// which carries no <c>[Resource]</c> override.
///
/// Every test here wires the real behavior in front of the real
/// <see cref="UpdatePluginDefinitionCommandHandler.Handle"/> as the pipeline's <c>next</c>
/// delegate. Only <see cref="IRestrictedFieldsResolver"/> and the handler's own infra
/// dependencies are mocked, so a rejection here means the handler genuinely never ran and the
/// domain entity genuinely never changed.
/// </summary>
public sealed class UpdatePluginDefinitionFieldRestrictionTests
{
    private readonly IPluginDefinitionRepository _pluginRepo =
        Substitute.For<IPluginDefinitionRepository>();
    private readonly IPluginsUnitOfWork _uow = Substitute.For<IPluginsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdatePluginDefinitionCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdatePluginDefinitionCommand,
        Result<bool>
    > _behavior;
    private readonly PluginDefinition _definition;

    private readonly Guid _definitionId = Guid.NewGuid();
    private const string OriginalDescription = "original description";

    public UpdatePluginDefinitionFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _definition = new PluginDefinition
        {
            Id = _definitionId,
            Key = "some-plugin",
            Name = "Some Plugin",
            NameAr = "بعض الإضافات",
            Description = OriginalDescription,
            DescriptionAr = "الوصف الأصلي",
            ManifestJson = "{\"original\":true}",
        };
        _pluginRepo.GetByIdAsync(_definitionId, Arg.Any<CancellationToken>()).Returns(_definition);

        _handler = new UpdatePluginDefinitionCommandHandler(_pluginRepo, _uow);

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdatePluginDefinitionCommand,
            Result<bool>
        >(_restrictedFieldsResolver, _localizer);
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

    private static UpdatePluginDefinitionCommand MakeCommand(Guid id, string description) =>
        new(
            id,
            "Some Plugin",
            "بعض الإضافات",
            description,
            "الوصف الأصلي",
            PluginTier.Tier2,
            PluginScope.Tenant,
            "{\"original\":true}",
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null
        );

    private Task<Result<bool>> RunThroughBehavior(UpdatePluginDefinitionCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (a) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        SetRestrictedFields(); // nothing restricted for "plugincatalog"

        var command = MakeCommand(_definitionId, "new description");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _definition.Description.Should().Be("new description");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Description restricted, real value sent -> Forbidden, entity left unchanged, no save.
    [Fact]
    public async Task Handle_DescriptionRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("Description");

        var command = MakeCommand(_definitionId, "attacker-controlled description");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker-controlled description");
        error.Message.Should().NotContain("Description");
        _definition.Description.Should().Be(OriginalDescription);
        _pluginRepo.DidNotReceive().Update(Arg.Any<PluginDefinition>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Description restricted on a DIFFERENT resource key ("plugindatastore", not
    // "plugincatalog") -> unaffected passthrough. Proves the enforcement resolves restricted
    // fields for THIS command's own resource key only, not any resource that happens to
    // restrict a field of the same name.
    [Fact]
    public async Task Handle_DescriptionRestrictedOnDifferentResource_PassesThrough_AndUpdatesDescription()
    {
        SetRestrictedFields(); // "plugincatalog" itself has no restriction configured
        SetRestrictedFieldsForOtherResource("plugindatastore", "Description");

        var command = MakeCommand(_definitionId, "new description");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _definition.Description.Should().Be("new description");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
