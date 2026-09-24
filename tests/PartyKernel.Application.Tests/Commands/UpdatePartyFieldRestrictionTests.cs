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

using Entity = PartyKernel.Domain.Entities.Party;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdatePartyCommand"/> ("parties" resource, restriction candidate:
/// <c>DisplayName</c>), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdatePartyCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// <c>DisplayName</c> genuinely never changed. <c>LinkedAdminId</c>/<c>LinkedUserId</c> are left
/// null throughout so the cross-module adapter validation branches are not exercised -- they are
/// out of scope for this guard.
/// </summary>
public sealed class UpdatePartyFieldRestrictionTests
{
    private readonly IPartyRepository _repository = Substitute.For<IPartyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdatePartyCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdatePartyCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private const string EncryptedId = "enc-party-id";
    private const string OriginalDisplayName = "Old Name";

    public UpdatePartyFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);

        _entity = new Entity
        {
            Id = _id,
            Type = PartyType.Person,
            DisplayName = OriginalDisplayName,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);

        _handler = new UpdatePartyCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _userReader,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdatePartyCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdatePartyCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) DisplayName NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DisplayNameNotRestricted_RealValueSent_UpdatesDisplayName()
    {
        SetRestrictedFields("parties"); // nothing restricted for "parties"

        var command = new UpdatePartyCommand(EncryptedId, PartyType.Organization, "New Name", null, null);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.DisplayName.Should().Be("New Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) DisplayName restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_DisplayNameRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("parties", "DisplayName");

        var command = new UpdatePartyCommand(EncryptedId, PartyType.Organization, "Attacker Name", null, null);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Name");
        error.Message.Should().NotContain("DisplayName");
        _entity.DisplayName.Should().Be(OriginalDisplayName);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) DisplayName restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("contactpoints", not this handler's "parties") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_DisplayNameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("contactpoints", "DisplayName");
        // "parties" itself has nothing restricted.
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("parties", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdatePartyCommand(EncryptedId, PartyType.Organization, "New Name", null, null);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.DisplayName.Should().Be("New Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
