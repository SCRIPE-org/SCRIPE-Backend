using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Interfaces;
using TestCommon.Helpers;
using Xunit;

namespace OrganizationCore.Application.Tests.Commands;

using Entity = OrganizationCore.Domain.Entities.LegalEntity;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateLegalEntityCommand"/> ("legalentities" resource, restriction candidates:
/// <c>Name</c> and <c>RegistrationNumber</c>; <c>DefaultTimeZone</c> is locale/config, not a
/// restrictable business field, and is intentionally out of scope), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 3.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateLegalEntityCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// <c>LegalEntity.RegistrationNumber</c> genuinely never changed, not merely that some layer
/// returned an error.
///
/// <c>UpdateLegalEntityCommandHandler</c> assigns <c>RegistrationNumber</c> unconditionally (no
/// <c>!= null</c> guard) -- like <c>UpdateStaffMemberCommandHandler</c> in Wave 1, "omitting
/// RegistrationNumber" does not leave it unchanged; it clears it. That accepted trade-off is
/// documented on <see cref="UpdateLegalEntityCommand.RestrictableResource"/> and is exercised,
/// not hidden, by
/// <see cref="Handle_RegistrationNumberRestricted_RequestOmitsIt_PassesThrough_ButSilentlyClearsIt"/>.
/// </summary>
public sealed class UpdateLegalEntityFieldRestrictionTests
{
    private readonly ILegalEntityRepository _repository = Substitute.For<ILegalEntityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateLegalEntityCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateLegalEntityCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _legalEntityId = Guid.NewGuid();
    private readonly Guid _ownTenantId = Guid.NewGuid();
    private const string EncryptedId = "enc-legalentity-id";
    private const string OriginalName = "Original Legal Entity";
    private const string OriginalRegistrationNumber = "REG-ORIGINAL";

    public UpdateLegalEntityFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(EncryptedId).Returns(_legalEntityId);

        _entity = new Entity
        {
            Id = _legalEntityId,
            Name = OriginalName,
            RegistrationNumber = OriginalRegistrationNumber,
            Country = "US",
            TenantId = _ownTenantId,
        };
        _repository.GetByIdAsync(_legalEntityId, Arg.Any<CancellationToken>()).Returns(_entity);

        _handler = new UpdateLegalEntityCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _localizer,
            _currentUser
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateLegalEntityCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateLegalEntityCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) RegistrationNumber NOT restricted, real value sent -> unchanged behavior, succeeds.
    [Fact]
    public async Task Handle_RegistrationNumberNotRestricted_RealValueSent_UpdatesIt()
    {
        SetRestrictedFields("legal-entities"); // nothing restricted for "legal-entities"

        var command = new UpdateLegalEntityCommand(
            EncryptedId,
            OriginalName,
            "REG-NEW",
            "US",
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.RegistrationNumber.Should().Be("REG-NEW");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) RegistrationNumber restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_RegistrationNumberRestricted_RealValueSent_ReturnsForbidden_AndLeavesItUnchanged()
    {
        SetRestrictedFields("legal-entities", "RegistrationNumber");

        var command = new UpdateLegalEntityCommand(
            EncryptedId,
            OriginalName,
            "REG-ATTACKER",
            "US",
            null
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("REG-ATTACKER");
        error.Message.Should().NotContain("RegistrationNumber");
        _entity.RegistrationNumber.Should().Be(OriginalRegistrationNumber);
        _entity.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) RegistrationNumber restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("business-units", not this handler's "legal-entities") -> passes through
    // unaffected, proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_RegistrationNumberRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("business-units", "RegistrationNumber");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("legal-entities", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateLegalEntityCommand(
            EncryptedId,
            OriginalName,
            "REG-NEW",
            "US",
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.RegistrationNumber.Should().Be("REG-NEW");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Accepted limitation (documented on UpdateLegalEntityCommand.RestrictableResource, not a
    // bug fixed here): the handler assigns RegistrationNumber unconditionally, with no
    // `!= null` guard. A caller restricted from RegistrationNumber cannot write a non-default
    // value through (case (a) above), but CAN still send null (the ordinary "omit this field"
    // shape) and have it pass the behavior's default-value check -- which then silently clears
    // the field, because the handler has no patch-safety logic to fall back on. This locks in
    // that known, accepted product-wide trade-off so a future change to it is a deliberate,
    // visible diff.
    [Fact]
    public async Task Handle_RegistrationNumberRestricted_RequestOmitsIt_PassesThrough_ButSilentlyClearsIt()
    {
        SetRestrictedFields("legal-entities", "RegistrationNumber");

        var command = new UpdateLegalEntityCommand(EncryptedId, OriginalName, null, "US", null); // omitted

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.RegistrationNumber.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
