using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Queries;

using Entity = Hrms.Domain.Entities.StaffMember;

public sealed class GetStaffMemberByIdQueryHandlerTests
{
    private readonly IStaffMemberRepository _repository = Substitute.For<IStaffMemberRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids = new(new TestSecureIdCodec());
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IBranchReader _branchReader = Substitute.For<IBranchReader>();
    private readonly IDepartmentReader _departmentReader = Substitute.For<IDepartmentReader>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly GetStaffMemberByIdQueryHandler _handler;

    public GetStaffMemberByIdQueryHandlerTests()
    {
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.IsSuperAdmin.Returns(true);
        _handler = new GetStaffMemberByIdQueryHandler(
            _repository,
            _idEncryption,
            _ids,
            _l,
            _branchReader,
            _departmentReader,
            currentUser: _currentUser,
            scopeResolver: _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            EmployeeCode = "EMP-000001",
            Email = "layla.haddad@academy.eg",
            JobTitle = "Head Coach",
            HireDate = DateTime.UtcNow.Date,
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.Encrypt(id).Returns("enc-id");
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var query = new GetStaffMemberByIdQuery("enc-id");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be("enc-id");
        result.Value.FirstName.Should().Be("Layla");
        result.Value.LastName.Should().Be("Haddad");
        result.Value.HomeBranchName.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldPopulateHomeBranchName_WhenHomeBranchExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Ahmed",
            LastName = "HRMS-UAT",
            EmployeeCode = "EMP-000006",
            HomeBranchId = branchId,
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.Encrypt(id).Returns("enc-id");
        _idEncryption.Encrypt(branchId).Returns("enc-branch");
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Gezira Main Campus", "GMC", true));

        var query = new GetStaffMemberByIdQuery("enc-id");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.HomeBranchId.Should().Be("enc-branch");
        result.Value.HomeBranchName.Should().Be("Gezira Main Campus");
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad").Returns(Guid.Empty);

        var query = new GetStaffMemberByIdQuery("bad");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("nf");

        var query = new GetStaffMemberByIdQuery("enc-id");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldPopulatePrimaryDepartmentDetails_WhenPrimaryDepartmentExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Ahmed",
            LastName = "Nabil",
            EmployeeCode = "EMP-000007",
            HomeBranchId = branchId,
            PrimaryDepartmentId = deptId,
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.Encrypt(id).Returns("enc-id");
        _idEncryption.Encrypt(branchId).Returns("enc-branch");
        _idEncryption.Encrypt(deptId).Returns("enc-dept");
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Gezira Main Campus", "GMC", true));
        _departmentReader
            .GetByIdAsync(tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    deptId,
                    tenantId,
                    "Engineering",
                    branchId,
                    true,
                    "ENG",
                    "Engineering",
                    "الهندسة"
                )
            );

        var query = new GetStaffMemberByIdQuery("enc-id");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.PrimaryDepartmentId.Should().Be("enc-dept");
        result.Value.PrimaryDepartmentName.Should().Be("Engineering");
        result.Value.PrimaryDepartmentNameEn.Should().Be("Engineering");
        result.Value.PrimaryDepartmentNameAr.Should().Be("الهندسة");
        result.Value.PrimaryDepartmentCode.Should().Be("ENG");
    }
}
