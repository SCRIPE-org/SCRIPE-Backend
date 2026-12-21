using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Commands;

public sealed class DepartmentAssignmentGuardTests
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
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public DepartmentAssignmentGuardTests()
    {
        _scopeResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
    }

    [Fact]
    public async Task CreateStaffMember_ShouldRejectPrimaryDepartmentWithoutHomeBranch()
    {
        var tenantId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _idEncryption.TryDecrypt("enc-dept").Returns(deptId);

        var handler = new CreateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _l,
            _currentUser,
            _featureChecker,
            scopeResolver: _scopeResolver
        );

        var cmd = new CreateStaffMemberCommand(
            null,
            "Omar",
            "Khaled",
            "omar@test.local",
            HomeBranchId: null,
            PrimaryDepartmentId: "enc-dept"
        );

        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _repository
            .DidNotReceive()
            .AddAsync(Arg.Any<StaffMember>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateStaffMember_ShouldRejectPrimaryDepartmentWhenHomeBranchCleared()
    {
        var tenantId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var existing = new StaffMember
        {
            Id = staffId,
            TenantId = tenantId,
            HomeBranchId = Guid.NewGuid(),
            HireDate = DateTime.UtcNow,
        };
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-staff").Returns(staffId);
        _repository.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new UpdateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _l,
            _currentUser,
            scopeResolver: _scopeResolver
        );

        var cmd = new UpdateStaffMemberCommand(
            "enc-staff",
            null,
            "Omar",
            "Khaled",
            "omar@test.local",
            HomeBranchId: null,
            PrimaryDepartmentId: "enc-dept"
        );

        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
