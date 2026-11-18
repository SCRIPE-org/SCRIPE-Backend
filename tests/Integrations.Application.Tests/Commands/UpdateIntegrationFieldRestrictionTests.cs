using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Integrations.Application.Abstractions;
using Integrations.Application.Commands;
using Integrations.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Integrations.Application.Tests.Commands;

using Entity = Integrations.Domain.Entities.Integration;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateIntegrationCommand"/> ("integrations" resource) per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 4.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateIntegrationCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// the entity's <c>Description</c> genuinely never changed.
///
/// No omission-passthrough case: <see cref="UpdateIntegrationCommandHandler"/> unconditionally
/// assigns <c>Description</c> (no <c>!= null</c> guard), so it is not patch-safe -- documented
/// as the accepted limitation on <see cref="UpdateIntegrationCommand.RestrictableResource"/>.
/// </summary>
public sealed class UpdateIntegrationFieldRestrictionTests
{
    private readonly IIntegrationRepository _repository = Substitute.For<IIntegrationRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IIntegrationsUnitOfWork _unitOfWork =
        Substitute.For<IIntegrationsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateIntegrationCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateIntegrationCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private const string EncryptedId = "encrypted-integration-id";
    private const string OriginalDescription = "Original description";

    public UpdateIntegrationFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);

        _entity = new Entity
        {
            Id = _id,
            Name = "Old Name",
            Description = OriginalDescription,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);
        _repository
            .NameExistsAsync(Arg.Any<string>(), _id, Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new UpdateIntegrationCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateIntegrationCommand, Result>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateIntegrationCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        SetRestrictedFields("integrations"); // nothing restricted

        var command = new UpdateIntegrationCommand(
            EncryptedId,
            "New Name",
            "New description",
            true
        );

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeTrue();
        _entity.Description.Should().Be("New description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Description restricted, real (non-default) value sent -> Forbidden, entity unchanged.
    [Fact]
    public async Task Handle_DescriptionRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("integrations", "Description");

        var command = new UpdateIntegrationCommand(
            EncryptedId,
            "New Name",
            "Attacker description",
            true
        );

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Message.Should().NotContain("Description");
        result.Error.Message.Should().NotContain("Attacker description");
        _entity.Description.Should().Be(OriginalDescription);
        _entity.Name.Should().Be("Old Name");
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Description restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("facilities", not this handler's "integrations") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_DescriptionRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("facilities", "Description");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("integrations", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateIntegrationCommand(
            EncryptedId,
            "New Name",
            "New description",
            true
        );

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeTrue();
        _entity.Description.Should().Be("New description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
