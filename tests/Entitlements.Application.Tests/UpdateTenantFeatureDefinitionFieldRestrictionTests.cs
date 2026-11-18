using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantFeatureDefinitions.UpdateTenantFeatureDefinition;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateTenantFeatureDefinitionCommand"/> implements
/// <see cref="IHasRestrictableFields"/> for resource "tenantfeaturedefinitions" -- candidates
/// DisplayNameEn, DisplayNameAr, Description. All three are nullable and assigned unconditionally
/// by <c>UpdateTenantFeatureDefinitionCommandHandler</c> (no <c>!= null</c> guard);
/// omission-clears is an accepted, documented limitation (see the command's own remarks), not a
/// bug tested here.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateTenantFeatureDefinitionCommandHandler"/> -- only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked.
/// </summary>
public sealed class UpdateTenantFeatureDefinitionFieldRestrictionTests
{
    private readonly ITenantFeatureDefinitionRepository _repository =
        Substitute.For<ITenantFeatureDefinitionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _resolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateTenantFeatureDefinitionCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateTenantFeatureDefinitionCommand,
        Result
    > _behavior;

    private static readonly Guid DefinitionId = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();
    private const string EncodedDefinitionId = "definition-id";
    private const string EncodedTenantId = "tenant-id";
    private const string OriginalDisplayNameEn = "Original Display Name";

    private readonly TenantFeatureDefinition _definition;

    public UpdateTenantFeatureDefinitionFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _localizer
            .AlreadyExists(Arg.Any<string>())
            .Returns(ci => $"{ci.Arg<string>()} already exists");

        _idEncryption.TryDecrypt(EncodedDefinitionId).Returns(DefinitionId);
        _idEncryption.TryDecrypt(EncodedTenantId).Returns(TenantId);

        _definition = new TenantFeatureDefinition
        {
            Id = DefinitionId,
            TenantId = TenantId,
            Key = "max_projects",
            DisplayNameEn = OriginalDisplayNameEn,
            ValueType = FeatureValueType.Numeric,
            DefaultValue = "5",
            IsDeleted = false,
        };
        _repository.GetByIdAsync(DefinitionId, Arg.Any<CancellationToken>()).Returns(_definition);
        _repository
            .KeyExistsAsync(
                TenantId,
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        _handler = new UpdateTenantFeatureDefinitionCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateTenantFeatureDefinitionCommand,
            Result
        >(_resolver, _localizer);
    }

    private static UpdateTenantFeatureDefinitionCommand BuildCommand(
        string? displayNameEn = "New Display Name"
    ) =>
        new(
            EncodedDefinitionId,
            EncodedTenantId,
            "max_projects",
            displayNameEn,
            null,
            "Numeric",
            "5",
            null,
            null,
            0,
            true
        );

    private void SetRestrictedFields(params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _resolver
            .GetRestrictedFieldsAsync("tenantfeaturedefinitions", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateTenantFeatureDefinitionCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsHasRestrictableFields_ForTenantFeatureDefinitionsResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        ((IHasRestrictableFields)command)
            .RestrictableResource.Should()
            .Be("tenantfeaturedefinitions");
    }

    // (b) DisplayNameEn NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DisplayNameEnNotRestricted_RealValueSent_UpdatesDisplayNameEn()
    {
        SetRestrictedFields(); // nothing restricted

        var command = BuildCommand("New Display Name");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _definition.DisplayNameEn.Should().Be("New Display Name");
        _repository.Received(1).Update(_definition);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) DisplayNameEn restricted, real value sent -> Forbidden, entity unchanged, no update/save.
    [Fact]
    public async Task Handle_DisplayNameEnRestricted_RealValueSent_ReturnsForbidden_AndLeavesUnchanged()
    {
        SetRestrictedFields("DisplayNameEn");

        var command = BuildCommand("attacker-supplied-display-name");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker-supplied-display-name");
        error.Message.Should().NotContain("DisplayNameEn");
        _definition.DisplayNameEn.Should().Be(OriginalDisplayNameEn);
        _repository.DidNotReceive().Update(Arg.Any<TenantFeatureDefinition>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectTenantFeatureDefinitionsWrite()
    {
        _resolver
            .GetRestrictedFieldsAsync("features", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new HashSet<string>(new[] { "DisplayNameEn" }, StringComparer.OrdinalIgnoreCase)
                )
            );
        SetRestrictedFields(); // nothing restricted for "tenantfeaturedefinitions"

        var command = BuildCommand("New Display Name");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _definition.DisplayNameEn.Should().Be("New Display Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) DisplayNameEn restricted, request OMITS DisplayNameEn (sends null) -> passthrough --
    // proves the mechanism does not false-positive on ordinary omission.
    [Fact]
    public async Task Handle_DisplayNameEnRestricted_RequestOmitsDisplayNameEn_PassesThrough()
    {
        SetRestrictedFields("DisplayNameEn");

        var command = BuildCommand(displayNameEn: null); // DisplayNameEn omitted (null)

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
