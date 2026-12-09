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

using Entity = OrganizationCore.Domain.Entities.Team;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateTeamCommand"/> ("teams" resource, restriction candidate: <c>Name</c> -- a
/// pure mandatory field with no nullable/omission-clears component), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 3.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateTeamCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// <c>Team.Name</c> genuinely never changed, not merely that some layer returned an error.
///
/// <c>Name</c> is a mandatory positional field here (no <c>string?</c>), so there is no
/// patch-safe "omit this field" shape to test -- unlike <c>UpdateSiteCommand.Address</c> or
/// <c>UpdateLegalEntityCommand.RegistrationNumber</c> elsewhere in this wave.
/// </summary>
public sealed class UpdateTeamFieldRestrictionTests
{
    private readonly ITeamRepository _repository = Substitute.For<ITeamRepository>();
    private readonly IDepartmentRepository _departmentRepository =
        Substitute.For<IDepartmentRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateTeamCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateTeamCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _teamId = Guid.NewGuid();
    private readonly Guid _ownTenantId = Guid.NewGuid();
    private readonly Guid _departmentId = Guid.NewGuid();
    private const string EncryptedId = "enc-team-id";
    private const string EncryptedDepartmentId = "enc-department-id";
    private const string OriginalName = "Original Team";

    public UpdateTeamFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(EncryptedId).Returns(_teamId);
        _idEncryption.TryDecrypt(EncryptedDepartmentId).Returns(_departmentId);

        var existingDepartmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _entity = new Entity
        {
            Id = _teamId,
            Name = OriginalName,
            DepartmentId = existingDepartmentId,
            TenantId = _ownTenantId,
        };
        _repository.GetByIdAsync(_teamId, Arg.Any<CancellationToken>()).Returns(_entity);
        _departmentRepository
            .GetByIdAsync(existingDepartmentId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Department
                {
                    Id = existingDepartmentId,
                    TenantId = _ownTenantId,
                    BranchId = branchId,
                }
            );
        _departmentRepository
            .GetByIdAsync(_departmentId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Department
                {
                    Id = _departmentId,
                    TenantId = _ownTenantId,
                    BranchId = branchId,
                }
            );

        _handler = new UpdateTeamCommandHandler(
            _repository,
            _departmentRepository,
            _idEncryption,
            _unitOfWork,
            _localizer,
            _currentUser,
            _scopeResolver
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateTeamCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateTeamCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Name NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_NameNotRestricted_RealValueSent_UpdatesName()
    {
        SetRestrictedFields("teams"); // nothing restricted for "teams"

        var command = new UpdateTeamCommand(EncryptedId, "New Team Name", EncryptedDepartmentId);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Name.Should().Be("New Team Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Name restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_NameRestricted_RealValueSent_ReturnsForbidden_AndLeavesNameUnchanged()
    {
        SetRestrictedFields("teams", "Name");

        var command = new UpdateTeamCommand(
            EncryptedId,
            "Attacker Team Name",
            EncryptedDepartmentId
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Team Name");
        error.Message.Should().NotContain("Name");
        _entity.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Name restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("departments", not this handler's "teams") -> passes through unaffected, proving the
    // resource-key scoping actually matters.
    [Fact]
    public async Task Handle_NameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("departments", "Name");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("teams", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateTeamCommand(EncryptedId, "New Team Name", EncryptedDepartmentId);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Name.Should().Be("New Team Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
