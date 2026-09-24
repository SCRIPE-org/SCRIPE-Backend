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

using Entity = PartyKernel.Domain.Entities.PartyOrganization;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdatePartyOrganizationCommand"/> ("partyorganizations" resource, restriction
/// candidates: <c>LegalName</c> and <c>TaxId</c> -- a tax/financial identifier), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdatePartyOrganizationCommandHandler.Handle"/> as the
/// pipeline's <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the
/// handler's own infra dependencies are mocked, so a rejection here means the handler genuinely
/// never ran.
///
/// <see cref="Handle_TaxIdRestricted_NullSent_PassesThrough_ButClearsTaxId"/> exercises the
/// documented accepted limitation on <see cref="UpdatePartyOrganizationCommand.RestrictableResource"/>:
/// unlike <c>UpdateAdminCommand</c>'s patch semantics, this handler assigns <c>TaxId</c>
/// unconditionally (no <c>!= null</c> guard), so a restricted caller sending an explicit
/// <c>null</c> is indistinguishable from "not sent" to the behavior and the write is NOT
/// rejected -- the field is silently cleared instead. This is a known, accepted trade-off, not a
/// bug this test is asserting should be fixed.
/// </summary>
public sealed class UpdatePartyOrganizationFieldRestrictionTests
{
    private readonly IPartyOrganizationRepository _repository = Substitute.For<IPartyOrganizationRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdatePartyOrganizationCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdatePartyOrganizationCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _partyId = Guid.NewGuid();
    private const string EncryptedId = "enc-partyorg-id";
    private const string OriginalLegalName = "Old Legal Name";
    private const string OriginalTaxId = "EG-0000000";

    public UpdatePartyOrganizationFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);

        _entity = new Entity
        {
            Id = _id,
            PartyId = _partyId,
            LegalName = OriginalLegalName,
            TaxId = OriginalTaxId,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);
        _partyRepository
            .GetByIdAsync(_partyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = _partyId, Type = PartyType.Organization });

        _handler = new UpdatePartyOrganizationCommandHandler(
            _repository,
            _partyRepository,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdatePartyOrganizationCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdatePartyOrganizationCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) LegalName NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_LegalNameNotRestricted_RealValueSent_UpdatesLegalName()
    {
        SetRestrictedFields("partyorganizations"); // nothing restricted

        var command = new UpdatePartyOrganizationCommand(EncryptedId, _partyId, "New Legal Name", OriginalTaxId);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.LegalName.Should().Be("New Legal Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) LegalName restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_LegalNameRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("partyorganizations", "LegalName");

        var command = new UpdatePartyOrganizationCommand(EncryptedId, _partyId, "Attacker LLC", OriginalTaxId);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker LLC");
        error.Message.Should().NotContain("LegalName");
        _entity.LegalName.Should().Be(OriginalLegalName);
        _entity.TaxId.Should().Be(OriginalTaxId);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) LegalName restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("partypeople", not this handler's "partyorganizations") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_LegalNameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("partypeople", "LegalName");
        // "partyorganizations" itself has nothing restricted.
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("partyorganizations", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdatePartyOrganizationCommand(EncryptedId, _partyId, "New Legal Name", OriginalTaxId);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.LegalName.Should().Be("New Legal Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // TaxId restricted, real (non-default) value sent -> Forbidden, entity left unchanged.
    // Same shape as (a) for the second restriction candidate.
    [Fact]
    public async Task Handle_TaxIdRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("partyorganizations", "TaxId");

        var command = new UpdatePartyOrganizationCommand(EncryptedId, _partyId, OriginalLegalName, "EG-9999999");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.TaxId.Should().Be(OriginalTaxId);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Known, accepted limitation (documented on RestrictableResource): TaxId is nullable and
    // the handler assigns it unconditionally, so an explicit null is indistinguishable from
    // "not sent" -- the behavior does not block it, and the handler then clears TaxId to null.
    // This test documents the gap; it is not asserting the gap should be closed here.
    [Fact]
    public async Task Handle_TaxIdRestricted_NullSent_PassesThrough_ButClearsTaxId()
    {
        SetRestrictedFields("partyorganizations", "TaxId");

        var command = new UpdatePartyOrganizationCommand(EncryptedId, _partyId, OriginalLegalName, null);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.TaxId.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
