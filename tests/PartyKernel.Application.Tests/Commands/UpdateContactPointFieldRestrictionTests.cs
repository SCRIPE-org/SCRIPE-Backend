using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using AwesomeAssertions;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;
using TestCommon.Helpers;
using Xunit;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.ContactPoint;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateContactPointCommand"/> ("contactpoints" resource, restriction candidate:
/// <c>Value</c> -- the actual contact detail this record carries), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateContactPointCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// <c>Value</c> genuinely never changed.
/// </summary>
public sealed class UpdateContactPointFieldRestrictionTests
{
    private readonly IContactPointRepository _repository = Substitute.For<IContactPointRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateContactPointCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateContactPointCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _partyId = Guid.NewGuid();
    private const string EncryptedId = "enc-contactpoint-id";
    private const string OriginalValue = "+20 100 234 5678";

    public UpdateContactPointFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);

        _entity = new Entity
        {
            Id = _id,
            PartyId = _partyId,
            Type = ContactPointType.Phone,
            Value = OriginalValue,
            IsPrimary = false,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);
        _partyRepository
            .GetByIdAsync(_partyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = _partyId });

        _handler = new UpdateContactPointCommandHandler(
            _repository,
            _partyRepository,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateContactPointCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateContactPointCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Value NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_ValueNotRestricted_RealValueSent_UpdatesValue()
    {
        SetRestrictedFields("contactpoints"); // nothing restricted for "contactpoints"

        var command = new UpdateContactPointCommand(
            EncryptedId,
            _partyId,
            ContactPointType.Email,
            "new@example.test",
            true
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Value.Should().Be("new@example.test");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Value restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_ValueRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("contactpoints", "Value");

        var command = new UpdateContactPointCommand(
            EncryptedId,
            _partyId,
            ContactPointType.Email,
            "attacker@example.test",
            true
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker@example.test");
        error.Message.Should().NotContain("Value");
        _entity.Value.Should().Be(OriginalValue);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Value restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("parties", not this handler's "contactpoints") -> passes through unaffected, proving the
    // resource-key scoping actually matters, not just "any restriction blocks everything".
    [Fact]
    public async Task Handle_ValueRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("parties", "Value");
        // "contactpoints" itself has nothing restricted.
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("contactpoints", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateContactPointCommand(
            EncryptedId,
            _partyId,
            ContactPointType.Email,
            "new@example.test",
            true
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Value.Should().Be("new@example.test");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
