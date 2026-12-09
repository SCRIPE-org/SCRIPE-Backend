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

using Entity = OrganizationCore.Domain.Entities.Department;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateDepartmentCommand"/> ("departments" resource, restriction candidate:
/// <c>Name</c> -- a pure mandatory field with no nullable/omission-clears component;
/// <c>ParentDepartmentId</c> is a structural tree-composition FK, not a restrictable business
/// field, and is intentionally out of scope), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 3.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateDepartmentCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// <c>Department.Name</c> genuinely never changed, not merely that some layer returned an error.
/// </summary>
public sealed class UpdateDepartmentFieldRestrictionTests
{
    private readonly IDepartmentRepository _repository = Substitute.For<IDepartmentRepository>();
    private readonly IBranchRepository _branchRepository = Substitute.For<IBranchRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateDepartmentCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateDepartmentCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _departmentId = Guid.NewGuid();
    private readonly Guid _ownTenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();
    private const string EncryptedId = "enc-department-id";
    private const string EncryptedBranchId = "enc-branch-id";
    private const string OriginalName = "Original Department";

    public UpdateDepartmentFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(EncryptedId).Returns(_departmentId);
        _idEncryption.TryDecrypt(EncryptedBranchId).Returns(_branchId);

        _entity = new Entity
        {
            Id = _departmentId,
            Name = OriginalName,
            BranchId = Guid.NewGuid(),
            TenantId = _ownTenantId,
        };
        _repository.GetByIdAsync(_departmentId, Arg.Any<CancellationToken>()).Returns(_entity);
        _branchRepository
            .GetByIdAsync(_branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = _branchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );

        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new UpdateDepartmentCommandHandler(
            _repository,
            _branchRepository,
            _idEncryption,
            _unitOfWork,
            _localizer,
            _currentUser,
            _scopeResolver
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateDepartmentCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateDepartmentCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Name NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_NameNotRestricted_RealValueSent_UpdatesName()
    {
        SetRestrictedFields("departments"); // nothing restricted for "departments"

        var command = new UpdateDepartmentCommand(
            EncryptedId,
            "New Department Name",
            EncryptedBranchId,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Name.Should().Be("New Department Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Name restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_NameRestricted_RealValueSent_ReturnsForbidden_AndLeavesNameUnchanged()
    {
        SetRestrictedFields("departments", "Name");

        var command = new UpdateDepartmentCommand(
            EncryptedId,
            "Attacker Department Name",
            EncryptedBranchId,
            null
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Department Name");
        error.Message.Should().NotContain("Name");
        _entity.Name.Should().Be(OriginalName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Name restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("teams", not this handler's "departments") -> passes through unaffected, proving the
    // resource-key scoping actually matters.
    [Fact]
    public async Task Handle_NameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("teams", "Name");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("departments", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateDepartmentCommand(
            EncryptedId,
            "New Department Name",
            EncryptedBranchId,
            null
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Name.Should().Be("New Department Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
