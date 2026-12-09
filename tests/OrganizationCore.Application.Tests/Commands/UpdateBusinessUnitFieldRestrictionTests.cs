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

using Entity = OrganizationCore.Domain.Entities.BusinessUnit;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateBusinessUnitCommand"/> ("businessunits" resource, restriction candidate:
/// <c>Name</c> -- a pure mandatory field with no nullable/omission-clears component;
/// <c>ParentBusinessUnitId</c> is a structural tree-composition FK, not a restrictable business
/// field, and is intentionally out of scope), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 3.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateBusinessUnitCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// <c>BusinessUnit.Name</c> genuinely never changed, not merely that some layer returned an
/// error.
/// </summary>
public sealed class UpdateBusinessUnitFieldRestrictionTests
{
    private readonly IBusinessUnitRepository _repository =
        Substitute.For<IBusinessUnitRepository>();
    private readonly ILegalEntityRepository _legalEntityRepository =
        Substitute.For<ILegalEntityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateBusinessUnitCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateBusinessUnitCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _businessUnitId = Guid.NewGuid();
    private readonly Guid _ownTenantId = Guid.NewGuid();
    private readonly Guid _legalEntityId = Guid.NewGuid();
    private const string EncryptedId = "enc-businessunit-id";
    private const string EncryptedLegalEntityId = "enc-legalentity-id";
    private const string OriginalName = "Original Business Unit";

    public UpdateBusinessUnitFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(EncryptedId).Returns(_businessUnitId);
        _idEncryption.TryDecrypt(EncryptedLegalEntityId).Returns(_legalEntityId);

        _entity = new Entity
        {
            Id = _businessUnitId,
            Name = OriginalName,
            LegalEntityId = Guid.NewGuid(),
            TenantId = _ownTenantId,
        };
        _repository.GetByIdAsync(_businessUnitId, Arg.Any<CancellationToken>()).Returns(_entity);
        _legalEntityRepository
            .GetByIdAsync(_legalEntityId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.LegalEntity
                {
                    Id = _legalEntityId,
                    TenantId = _ownTenantId,
                }
            );

        _handler = new UpdateBusinessUnitCommandHandler(
            _repository,
            _legalEntityRepository,
            _idEncryption,
            _unitOfWork,
            _localizer,
            _currentUser
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateBusinessUnitCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateBusinessUnitCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Name NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_NameNotRestricted_RealValueSent_UpdatesName()
    {
        SetRestrictedFields("business-units"); // nothing restricted for "business-units"

        var command = new UpdateBusinessUnitCommand(
            EncryptedId,
            "New Business Unit Name",
            EncryptedLegalEntityId,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Name.Should().Be("New Business Unit Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Name restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_NameRestricted_RealValueSent_ReturnsForbidden_AndLeavesNameUnchanged()
    {
        SetRestrictedFields("business-units", "Name");

        var command = new UpdateBusinessUnitCommand(
            EncryptedId,
            "Attacker Business Unit Name",
            EncryptedLegalEntityId,
            null
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Business Unit Name");
        error.Message.Should().NotContain("Name");
        _entity.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Name restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("legal-entities", not this handler's "business-units") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_NameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("legal-entities", "Name");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("business-units", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateBusinessUnitCommand(
            EncryptedId,
            "New Business Unit Name",
            EncryptedLegalEntityId,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Name.Should().Be("New Business Unit Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
