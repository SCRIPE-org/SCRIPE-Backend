using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Hrms.Application.Tests.Commands;

using Entity = Hrms.Domain.Entities.StaffMember;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateStaffMemberCommand"/> ("staffmembers" resource, restriction candidate:
/// <c>Email</c> -- one of FirstName/LastName/Email/JobTitle), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1.
/// </summary>
public sealed class UpdateStaffMemberFieldRestrictionTests
{
    private readonly IStaffMemberRepository _repository = Substitute.For<IStaffMemberRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly IBranchReader _branchReader = Substitute.For<IBranchReader>();
    private readonly IDepartmentReader _departmentReader = Substitute.For<IDepartmentReader>();
    private readonly IJobDefinitionRepository _jobDefinitionRepository =
        Substitute.For<IJobDefinitionRepository>();
    private readonly IJobGradeRepository _jobGradeRepository =
        Substitute.For<IJobGradeRepository>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateStaffMemberCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateStaffMemberCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _id = Guid.NewGuid();
    private const string EncryptedId = "enc-id";
    private const string OriginalEmail = "layla.haddad@academy.eg";

    public UpdateStaffMemberFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsSuperAdmin.Returns(true);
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
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);

        _entity = new Entity
        {
            Id = _id,
            TenantId = _tenantId,
            IdentityUserId = null,
            FirstName = "Layla",
            LastName = "Haddad",
            Email = OriginalEmail,
            JobTitle = "Assistant Coach",
            IsActive = true,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);

        _handler = new UpdateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _localizer,
            _currentUser,
            scopeResolver: _scopeResolver
        );

        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateStaffMemberCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateStaffMemberCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Email NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_EmailNotRestricted_RealValueSent_UpdatesEmail()
    {
        SetRestrictedFields("staff-members"); // nothing restricted for "staff-members"

        var command = new UpdateStaffMemberCommand(
            EncryptedId,
            null,
            "Layla",
            "Haddad",
            "new@academy.eg",
            JobTitle: "Head Coach",
            IsActive: true
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Email.Should().Be("new@academy.eg");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Email restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_EmailRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("staff-members", "Email");

        var command = new UpdateStaffMemberCommand(
            EncryptedId,
            null,
            "Layla",
            "Haddad",
            "attacker@academy.eg",
            JobTitle: "Head Coach",
            IsActive: true
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker@academy.eg");
        error.Message.Should().NotContain("Email");
        _entity.Email.Should().Be(OriginalEmail);
        _entity.JobTitle.Should().Be("Assistant Coach");
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Email restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    [Fact]
    public async Task Handle_EmailRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("staffcompetencies", "Email");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("staffmembers", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateStaffMemberCommand(
            EncryptedId,
            null,
            "Layla",
            "Haddad",
            "new@academy.eg",
            JobTitle: "Head Coach",
            IsActive: true
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Email.Should().Be("new@academy.eg");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_EmailRestricted_RequestOmitsEmail_PassesThrough_ButSilentlyClearsEmail()
    {
        SetRestrictedFields("staff-members", "Email");

        var command = new UpdateStaffMemberCommand(
            EncryptedId,
            null,
            "Layla",
            "Haddad",
            null,
            JobTitle: "Head Coach",
            IsActive: true
        ); // Email omitted

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Email.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
