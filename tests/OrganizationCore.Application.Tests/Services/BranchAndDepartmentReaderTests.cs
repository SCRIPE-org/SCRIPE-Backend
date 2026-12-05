using AstraFlow.Assertions;
using NSubstitute;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Infrastructure.Services;

namespace OrganizationCore.Application.Tests.Services;

public sealed class BranchAndDepartmentReaderTests
{
    [Fact]
    public async Task BranchReader_PopulatesTimeZone_AndRejectsSoftDeletedBranches()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deletedId = Guid.NewGuid();
        var repo = Substitute.For<IBranchRepository>();

        repo.GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new Branch
                {
                    Id = branchId,
                    TenantId = tenantId,
                    Name = "Gezira",
                    IsActive = true,
                    TimeZone = "Africa/Cairo",
                    IsDeleted = false,
                }
            );
        repo.GetByIdAsync(deletedId, Arg.Any<CancellationToken>())
            .Returns(
                new Branch
                {
                    Id = deletedId,
                    TenantId = tenantId,
                    Name = "Old",
                    IsActive = true,
                    TimeZone = "UTC",
                    IsDeleted = true,
                }
            );

        var reader = new BranchReader(repo);

        var ok = await reader.GetByIdAsync(tenantId, branchId, CancellationToken.None);
        var deleted = await reader.GetByIdAsync(tenantId, deletedId, CancellationToken.None);

        ok.IsSuccess.Should().BeTrue();
        ok.Value.TimeZone.Should().Be("Africa/Cairo");
        deleted.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task DepartmentReader_GetByIdsAsync_ReturnsMapFromRepositoryBatch()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptA = Guid.NewGuid();
        var deptB = Guid.NewGuid();
        var repo = Substitute.For<IDepartmentRepository>();

        repo.GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Department>
                {
                    new()
                    {
                        Id = deptA,
                        TenantId = tenantId,
                        BranchId = branchId,
                        Code = "HR",
                        Name = "HR",
                        NameEn = "Human Resources",
                        NameAr = "الموارد البشرية",
                        IsActive = true,
                    },
                    new()
                    {
                        Id = deptB,
                        TenantId = tenantId,
                        BranchId = branchId,
                        Code = "FIN",
                        Name = "Finance",
                        NameEn = "Finance",
                        NameAr = "المالية",
                        IsActive = true,
                    },
                }
            );

        var reader = new DepartmentReader(repo);
        var map = await reader.GetByIdsAsync(
            tenantId,
            new[] { deptA, deptB },
            CancellationToken.None
        );

        map.Should().HaveCount(2);
        map[deptA].NameEn.Should().Be("Human Resources");
        map[deptB].Code.Should().Be("FIN");
        await repo.Received(1)
            .GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
    }
}
