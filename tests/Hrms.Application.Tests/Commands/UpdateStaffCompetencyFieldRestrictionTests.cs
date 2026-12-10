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

using Entity = Hrms.Domain.Entities.StaffCompetency;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateStaffCompetencyCommand"/> ("staff-competencies" resource, restriction
/// candidate: <c>CompetencyName</c>), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateStaffCompetencyCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran.
/// </summary>
public sealed class UpdateStaffCompetencyFieldRestrictionTests
{
    private readonly IStaffCompetencyRepository _repository =
        Substitute.For<IStaffCompetencyRepository>();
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

    private readonly UpdateStaffCompetencyCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateStaffCompetencyCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffMemberId = Guid.NewGuid();
    private readonly Guid _id = Guid.NewGuid();
    private const string EncryptedId = "enc-id";
    private const string OriginalCompetencyName = "Goalkeeper Coaching";

    public UpdateStaffCompetencyFieldRestrictionTests()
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
            CompetencyName = OriginalCompetencyName,
            Level = "Intermediate",
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);

        _handler = new UpdateStaffCompetencyCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _staffReader,
            _localizer,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateStaffCompetencyCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateStaffCompetencyCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) CompetencyName NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_CompetencyNameNotRestricted_RealValueSent_UpdatesCompetencyName()
    {
        SetRestrictedFields("staff-competencies"); // nothing restricted for "staff-competencies"

        var command = new UpdateStaffCompetencyCommand(
            EncryptedId,
            "stf_1",
            "Tactical Analysis",
            "Advanced"
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.CompetencyName.Should().Be("Tactical Analysis");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) CompetencyName restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_CompetencyNameRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("staff-competencies", "CompetencyName");

        var command = new UpdateStaffCompetencyCommand(
            EncryptedId,
            "stf_1",
            "Tactical Analysis",
            "Advanced"
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Tactical Analysis");
        error.Message.Should().NotContain("CompetencyName");
        _entity.CompetencyName.Should().Be(OriginalCompetencyName);
        _entity.Level.Should().Be("Intermediate");
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) CompetencyName restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("staff-members", not this handler's "staff-competencies") -> passes through
    // unaffected, proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_CompetencyNameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("staff-members", "CompetencyName");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("staff-competencies", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateStaffCompetencyCommand(
            EncryptedId,
            "stf_1",
            "Tactical Analysis",
            "Advanced"
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.CompetencyName.Should().Be("Tactical Analysis");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
