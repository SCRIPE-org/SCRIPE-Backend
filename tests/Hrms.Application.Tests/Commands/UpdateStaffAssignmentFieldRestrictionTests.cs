using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Hrms.Application.Tests.Commands;

using Entity = Hrms.Domain.Entities.StaffAssignment;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateStaffAssignmentCommand"/> ("staff-assignments" resource, restriction
/// candidate: <c>AssignmentType</c>), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateStaffAssignmentCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran.
/// </summary>
public sealed class UpdateStaffAssignmentFieldRestrictionTests
{
    private readonly IStaffAssignmentRepository _repository =
        Substitute.For<IStaffAssignmentRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IStaffReader _staffReader = Substitute.For<IStaffReader>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _entityExistence =
        Substitute.For<IEntityExistenceRegistry>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateStaffAssignmentCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateStaffAssignmentCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffMemberId = Guid.NewGuid();
    private readonly Guid _id = Guid.NewGuid();
    private const string EncryptedId = "enc-id";
    private const string OriginalAssignmentType = "Primary";

    public UpdateStaffAssignmentFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _entityTypes
            .GetAll()
            .Returns([
                new EntityTypeItem(
                    "organization.site",
                    "OrganizationCore",
                    "Site",
                    "الموقع",
                    "sites"
                ),
            ]);
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);
        _idEncryption.TryDecrypt("stf_1").Returns(_staffMemberId);
        _idEncryption.TryDecrypt("site_9").Returns(Guid.NewGuid());
        _staffRepository
            .GetByIdAsync(_staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staffMemberId, TenantId = _tenantId });
        _staffReader
            .GetByIdAsync(_tenantId, _staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(_staffMemberId, _tenantId, "Test Staff", "test@example.com", true)
            );
        _entityExistence
            .ExistsAsync(
                "organization.site",
                Arg.Any<Guid>(),
                _tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _entity = new Entity
        {
            Id = _id,
            TenantId = _tenantId,
            StaffMemberId = "stf_1",
            OrganizationUnitId = "site_9",
            AssignmentType = OriginalAssignmentType,
            ValidFrom = new DateTime(2025, 3, 1),
            ValidTo = null,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);

        _handler = new UpdateStaffAssignmentCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _staffReader,
            _entityTypes,
            _entityExistence,
            _localizer,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateStaffAssignmentCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateStaffAssignmentCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) AssignmentType NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_AssignmentTypeNotRestricted_RealValueSent_UpdatesAssignmentType()
    {
        SetRestrictedFields("staff-assignments"); // nothing restricted for "staff-assignments"

        var command = new UpdateStaffAssignmentCommand(
            EncryptedId,
            "stf_1",
            "site_9",
            "Secondary",
            new DateTime(2025, 3, 1),
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.AssignmentType.Should().Be("Secondary");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) AssignmentType restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_AssignmentTypeRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("staff-assignments", "AssignmentType");

        var command = new UpdateStaffAssignmentCommand(
            EncryptedId,
            "stf_1",
            "site_9",
            "Secondary",
            new DateTime(2025, 3, 1),
            null
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Secondary");
        error.Message.Should().NotContain("AssignmentType");
        _entity.AssignmentType.Should().Be(OriginalAssignmentType);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) AssignmentType restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("staff-availabilities", not this handler's "staff-assignments") -> passes
    // through unaffected, proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_AssignmentTypeRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("staff-availabilities", "AssignmentType");
        // "staff-assignments" itself has nothing restricted.
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("staff-assignments", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateStaffAssignmentCommand(
            EncryptedId,
            "stf_1",
            "site_9",
            "Secondary",
            new DateTime(2025, 3, 1),
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.AssignmentType.Should().Be("Secondary");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
