using AstraFlow.Assertions;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Infrastructure.Services;

namespace OrganizationCore.Application.Tests.Services;

public sealed class DepartmentReaderTests
{
    private readonly IDepartmentRepository _repository = Substitute.For<IDepartmentRepository>();
    private readonly DepartmentReader _reader;

    public DepartmentReaderTests()
    {
        _reader = new DepartmentReader(_repository);
    }

    [Fact]
    public async Task GetByIdAsync_MatchingTenant_ReturnsSummaryWithBilingualFieldsAndCode()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var dept = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BranchId = branchId,
            Code = "DEPT-ENG",
            Name = "Legacy Eng",
            NameEn = "Engineering",
            NameAr = "الهندسة",
            IsActive = true,
        };
        _repository.GetByIdAsync(dept.Id, Arg.Any<CancellationToken>()).Returns(dept);

        var result = await _reader.GetByIdAsync(tenantId, dept.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(dept.Id);
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.BranchId.Should().Be(branchId);
        result.Value.Name.Should().Be("Engineering");
        result.Value.Code.Should().Be("DEPT-ENG");
        result.Value.NameEn.Should().Be("Engineering");
        result.Value.NameAr.Should().Be("الهندسة");
        result.Value.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetByIdAsync_FallsBackToLegacyName_WhenNameEnIsEmpty()
    {
        var tenantId = Guid.NewGuid();
        var dept = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BranchId = Guid.NewGuid(),
            Name = "Operations",
            NameEn = string.Empty,
            IsActive = false,
        };
        _repository.GetByIdAsync(dept.Id, Arg.Any<CancellationToken>()).Returns(dept);

        var result = await _reader.GetByIdAsync(tenantId, dept.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Operations");
        result.Value.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task GetByIdAsync_ForeignTenant_ReturnsIdenticalNotFoundAsAbsent()
    {
        var callerTenantId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var foreignDept = new Department
        {
            Id = deptId,
            TenantId = Guid.NewGuid(),
            Name = "Other",
        };
        _repository.GetByIdAsync(deptId, Arg.Any<CancellationToken>()).Returns(foreignDept);
        _repository
            .GetByIdAsync(Guid.Empty, Arg.Any<CancellationToken>())
            .Returns((Department?)null);

        var foreignResult = await _reader.GetByIdAsync(
            callerTenantId,
            deptId,
            CancellationToken.None
        );
        var absentResult = await _reader.GetByIdAsync(
            callerTenantId,
            Guid.Empty,
            CancellationToken.None
        );

        foreignResult.IsSuccess.Should().BeFalse();
        foreignResult.Error.Code.Should().Be(ErrorCodes.NotFound);
        foreignResult.Error.Should().Be(absentResult.Error);
    }
}
