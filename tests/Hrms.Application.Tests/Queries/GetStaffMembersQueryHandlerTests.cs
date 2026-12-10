using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Hrms.Application.Tests.Queries;

public sealed class GetStaffMembersQueryHandlerTests
{
    private readonly IStaffMemberRepository _repository = Substitute.For<IStaffMemberRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids = new(new TestSecureIdCodec());
    private readonly IBranchReader _branchReader = Substitute.For<IBranchReader>();
    private readonly IDepartmentReader _departmentReader = Substitute.For<IDepartmentReader>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly GetStaffMembersQueryHandler _handler;

    public GetStaffMembersQueryHandlerTests()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _currentUser.HasPermission("branches.scope-override").Returns(true);
        _scopeResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new GetStaffMembersQueryHandler(
            _repository,
            _idEncryption,
            _ids,
            _branchReader,
            _departmentReader,
            currentUser: _currentUser,
            scopeResolver: _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldPopulatePrimaryDepartmentDetails_InDirectoryResponse()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();

        var staff = new StaffMember
        {
            Id = staffId,
            TenantId = tenantId,
            EmployeeCode = "EMP-000010",
            FirstName = "Sara",
            LastName = "Mahmoud",
            FullName = "Sara Mahmoud",
            HomeBranchId = branchId,
            PrimaryDepartmentId = deptId,
            HireDate = DateTime.UtcNow.Date.AddMonths(-3),
            IsActive = true,
        };

        _idEncryption.Encrypt(staffId).Returns("enc-staff");
        _idEncryption.Encrypt(branchId).Returns("enc-branch");
        _idEncryption.Encrypt(deptId).Returns("enc-dept");

        _repository
            .GetScopedPagedAsync(
                1,
                20,
                null,
                null,
                null,
                null,
                null,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns((new List<StaffMember> { staff }, 1));

        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Zamalek HQ", "ZHQ", true));

        var summary = new DepartmentSummary(
            deptId,
            tenantId,
            "Human Resources",
            branchId,
            true,
            "HR",
            "Human Resources",
            "الموارد البشرية"
        );
        _departmentReader
            .GetByIdAsync(tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(summary);
        _departmentReader
            .GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, DepartmentSummary> { [deptId] = summary });

        // Act
        var result = await _handler.Handle(new GetStaffMembersQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle();
        var row = result.Value.Items[0];
        row.HomeBranchId.Should().Be("enc-branch");
        row.HomeBranchName.Should().Be("Zamalek HQ");
        row.PrimaryDepartmentId.Should().Be("enc-dept");
        row.PrimaryDepartmentName.Should().Be("Human Resources");
        row.PrimaryDepartmentNameEn.Should().Be("Human Resources");
        row.PrimaryDepartmentNameAr.Should().Be("الموارد البشرية");
        row.PrimaryDepartmentCode.Should().Be("HR");
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidFormat_WhenPrimaryDepartmentIdFilterIsMalformed()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad-dept-token").Returns((Guid?)null);

        // Act
        var result = await _handler.Handle(
            new GetStaffMembersQuery(PrimaryDepartmentId: "bad-dept-token"),
            CancellationToken.None
        );

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceiveWithAnyArgs().GetScopedPagedAsync(default, default);
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidFormat_WhenHomeBranchIdFilterIsMalformed()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad-branch-token").Returns(Guid.Empty);

        // Act
        var result = await _handler.Handle(
            new GetStaffMembersQuery(HomeBranchId: "bad-branch-token"),
            CancellationToken.None
        );

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceiveWithAnyArgs().GetScopedPagedAsync(default, default);
    }

    [Fact]
    public async Task Repository_GetScopedPagedAsync_ShouldFilterStatusesAccurately()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var options = new DbContextOptionsBuilder<SqlServerHrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var context = new SqlServerHrmsDbContext(
            options,
            new DatabaseOptions(),
            currentUser
        );

        var today = DateTime.UtcNow.Date;
        var activeStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-000001",
            FirstName = "Active",
            LastName = "User",
            HireDate = today.AddDays(-30),
            IsActive = true,
        };
        var probationStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-000002",
            FirstName = "Probation",
            LastName = "User",
            HireDate = today.AddDays(-10),
            ProbationStartDate = today.AddDays(-10),
            ProbationEndDate = today.AddDays(80),
            ProbationOutcome = "Pending",
            IsActive = true,
        };
        var endedByEndDateStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-000003",
            FirstName = "Ended",
            LastName = "ByDate",
            HireDate = today.AddDays(-120),
            EndDate = today.AddDays(-1),
            IsActive = true,
        };
        var terminatedStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-000004",
            FirstName = "Terminated",
            LastName = "Inactive",
            HireDate = today.AddDays(-120),
            IsActive = false,
        };
        var pendingStartStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-000005",
            FirstName = "Future",
            LastName = "Hire",
            HireDate = today.AddDays(10),
            IsActive = true,
        };

        context.StaffMembers.AddRange(
            activeStaff,
            probationStaff,
            endedByEndDateStaff,
            terminatedStaff,
            pendingStartStaff
        );
        await context.SaveChangesAsync();

        var repo = new StaffMemberRepository(context);

        // Act
        var (endedItems, endedCount) = await repo.GetScopedPagedAsync(1, 20, status: "ended");
        var (terminatedItems, terminatedCount) = await repo.GetScopedPagedAsync(
            1,
            20,
            status: "terminated"
        );
        var (activeItems, activeCount) = await repo.GetScopedPagedAsync(1, 20, status: "active");
        var (probationItems, probationCount) = await repo.GetScopedPagedAsync(
            1,
            20,
            status: "probation"
        );
        var (pendingItems, pendingCount) = await repo.GetScopedPagedAsync(
            1,
            20,
            status: "pendingstart"
        );

        // Assert
        endedCount.Should().Be(2);
        endedItems
            .Select(x => x.Id)
            .Should()
            .Contain(endedByEndDateStaff.Id)
            .And.Contain(terminatedStaff.Id);

        terminatedCount.Should().Be(2);
        terminatedItems
            .Select(x => x.Id)
            .Should()
            .Contain(endedByEndDateStaff.Id)
            .And.Contain(terminatedStaff.Id);

        activeCount.Should().Be(2);
        activeItems
            .Select(x => x.Id)
            .Should()
            .Contain(activeStaff.Id)
            .And.Contain(probationStaff.Id);

        probationCount.Should().Be(1);
        probationItems.Single().Id.Should().Be(probationStaff.Id);

        pendingCount.Should().Be(1);
        pendingItems.Single().Id.Should().Be(pendingStartStaff.Id);
    }
}
