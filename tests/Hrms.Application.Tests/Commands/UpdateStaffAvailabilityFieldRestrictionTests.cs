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

using Entity = Hrms.Domain.Entities.StaffAvailability;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateStaffAvailabilityCommand"/> ("staff-availabilities" resource). No live
/// PII/financial restriction candidate exists on this command today, so <c>DayOfWeek</c> stands
/// in as the test property per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1 -- the mechanism is
/// generic per-property-name and does not care whether the property is on a curated sensitivity
/// list.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateStaffAvailabilityCommandHandler.Handle"/> as the
/// pipeline's <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the
/// handler's own infra dependencies are mocked, so a rejection here means the handler genuinely
/// never ran.
/// </summary>
public sealed class UpdateStaffAvailabilityFieldRestrictionTests
{
    private readonly IStaffAvailabilityRepository _repository =
        Substitute.For<IStaffAvailabilityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IStaffReader _staffReader = Substitute.For<IStaffReader>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateStaffAvailabilityCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateStaffAvailabilityCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffMemberId = Guid.NewGuid();
    private readonly Guid _id = Guid.NewGuid();
    private const string EncryptedId = "enc-id";
    private const int OriginalDayOfWeek = 1;

    public UpdateStaffAvailabilityFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);
        _idEncryption.TryDecrypt("stf_1").Returns(_staffMemberId);
        _staffRepository
            .GetByIdAsync(_staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staffMemberId, TenantId = _tenantId });
        _staffReader
            .GetByIdAsync(_tenantId, _staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(_staffMemberId, _tenantId, "Test Staff", "test@example.com", true)
            );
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
            DayOfWeek = OriginalDayOfWeek,
            StartTime = "16:00",
            EndTime = "20:00",
            IsAvailable = true,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);

        _handler = new UpdateStaffAvailabilityCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _staffReader,
            _localizer,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateStaffAvailabilityCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateStaffAvailabilityCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) DayOfWeek NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DayOfWeekNotRestricted_RealValueSent_UpdatesDayOfWeek()
    {
        SetRestrictedFields("staff-availabilities"); // nothing restricted for "staff-availabilities"

        var command = new UpdateStaffAvailabilityCommand(
            EncryptedId,
            "stf_1",
            3,
            "17:00",
            "21:00",
            false
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.DayOfWeek.Should().Be(3);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) DayOfWeek restricted, real (non-default) value sent -> Forbidden, entity unchanged.
    [Fact]
    public async Task Handle_DayOfWeekRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("staff-availabilities", "DayOfWeek");

        var command = new UpdateStaffAvailabilityCommand(
            EncryptedId,
            "stf_1",
            3,
            "17:00",
            "21:00",
            false
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("DayOfWeek");
        _entity.DayOfWeek.Should().Be(OriginalDayOfWeek);
        _entity.StartTime.Should().Be("16:00");
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) DayOfWeek restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("staff-competencies", not this handler's "staff-availabilities") -> passes
    // through unaffected, proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_DayOfWeekRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("staff-competencies", "DayOfWeek");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("staff-availabilities", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateStaffAvailabilityCommand(
            EncryptedId,
            "stf_1",
            3,
            "17:00",
            "21:00",
            false
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.DayOfWeek.Should().Be(3);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
