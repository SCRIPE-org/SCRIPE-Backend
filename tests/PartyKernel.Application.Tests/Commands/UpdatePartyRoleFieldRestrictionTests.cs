using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;
using TestCommon.Helpers;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.PartyRole;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdatePartyRoleCommand"/> -- SCRIPE FLS write-path Tier 2 rollout, PartyKernel
/// module (see <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>).
///
/// No live PII/financial restriction candidate is identified for "partyroles" today; these
/// tests use <c>RoleType</c> as the restricted-field stand-in per the rollout plan's instruction
/// that the mechanism is generic per-property-name and does not require a curated sensitivity
/// list to be exercised.
///
/// Every test here wires the real behavior in front of the real
/// <see cref="UpdatePartyRoleCommandHandler.Handle"/> as the pipeline's <c>next</c> delegate.
/// Only <see cref="IRestrictedFieldsResolver"/> is mocked beyond the handler's own infra
/// dependencies -- so a rejection here means the handler genuinely never ran and the entity's
/// <c>RoleType</c> genuinely never changed, not merely that some layer returned an error.
/// </summary>
public sealed class UpdatePartyRoleFieldRestrictionTests
{
    private readonly IPartyRoleRepository _repository = Substitute.For<IPartyRoleRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdatePartyRoleCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdatePartyRoleCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _entityId = Guid.NewGuid();
    private readonly Guid _partyId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();

    public UpdatePartyRoleFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        _entity = new Entity
        {
            Id = _entityId,
            PartyId = _partyId,
            RoleType = PartyRoleType.Customer,
            ValidFrom = DateTime.UtcNow.AddMonths(-6),
            ValidTo = null,
        };
        _repository.GetByIdAsync(_entityId, Arg.Any<CancellationToken>()).Returns(_entity);
        _partyRepository
            .GetByIdAsync(_partyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = _partyId, TenantId = _tenantId });
        _entity.TenantId = _tenantId;

        _handler = new UpdatePartyRoleCommandHandler(
            _repository,
            _partyRepository,
            _unitOfWork,
            _l,
            _currentUser
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdatePartyRoleCommand, Result>(
            _restrictedFieldsResolver,
            _l
        );
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private UpdatePartyRoleCommand BuildCommand(PartyRoleType roleType) =>
        new(_entityId, _partyId, roleType, DateTime.UtcNow, null);

    private Task<Result> RunThroughBehavior(UpdatePartyRoleCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (a) RoleType NOT restricted, real non-default value sent -> unchanged behavior, update
    // succeeds.
    [Fact]
    public async Task Handle_RoleTypeNotRestricted_RealValueSent_UpdatesEntity()
    {
        SetRestrictedFields("partyroles"); // nothing restricted for "partyroles"

        var command = BuildCommand(PartyRoleType.Booker);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.RoleType.Should().Be(PartyRoleType.Booker);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) RoleType restricted, real non-default value sent -> Forbidden, entity left unchanged,
    // no save.
    [Fact]
    public async Task Handle_RoleTypeRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("partyroles", "RoleType");

        var command = BuildCommand(PartyRoleType.Booker);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("RoleType");
        _entity.RoleType.Should().Be(PartyRoleType.Customer);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) RoleType restricted, but keyed to a DIFFERENT resource than "partyroles" -> passes
    // through unaffected. Proves the resource-key scoping actually matters, not just "any
    // restriction blocks everything".
    [Fact]
    public async Task Handle_RoleTypeRestrictedForDifferentResource_PassesThroughUnaffected()
    {
        SetRestrictedFields("someotherresource", "RoleType");
        SetRestrictedFields("partyroles"); // nothing restricted for THIS resource

        var command = BuildCommand(PartyRoleType.Booker);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.RoleType.Should().Be(PartyRoleType.Booker);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
