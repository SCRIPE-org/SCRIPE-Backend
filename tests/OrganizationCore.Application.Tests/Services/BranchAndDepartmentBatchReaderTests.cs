using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Repositories;
using OrganizationCore.Infrastructure.Services;

namespace OrganizationCore.Application.Tests.Services;

public sealed class BranchAndDepartmentBatchReaderTests
{
    private sealed class TestOrgCoreDbContext(
        DbContextOptions<TestOrgCoreDbContext> options,
        ICurrentUser? currentUser = null
    )
        : OrganizationCoreDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            currentUser
        );

    private static TestOrgCoreDbContext CreateDb(Guid tenantId)
    {
        var dbUser = Substitute.For<ICurrentUser>();
        dbUser.TenantId.Returns(tenantId);
        dbUser.EffectiveTenantId.Returns(tenantId);
        dbUser.IsAuthenticated.Returns(true);
        dbUser.IsSuperAdmin.Returns(true);

        var options = new DbContextOptionsBuilder<TestOrgCoreDbContext>()
            .UseInMemoryDatabase($"orgcore-batch-{Guid.NewGuid():N}")
            .Options;
        return new TestOrgCoreDbContext(options, dbUser);
    }

    [Fact]
    public async Task BranchReader_And_DepartmentRepository_GetByIdsAsync_ChunkOver1000IdsForOracleSafety()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var buId = Guid.NewGuid();
        await using var db = CreateDb(tenantId);

        var branchIds = Enumerable.Range(0, 1050).Select(_ => Guid.NewGuid()).ToList();
        var deptIds = Enumerable.Range(0, 1050).Select(_ => Guid.NewGuid()).ToList();

        db.Set<Branch>()
            .AddRange(
                new Branch
                {
                    Id = branchIds[0],
                    TenantId = tenantId,
                    BusinessUnitId = buId,
                    Name = "Branch Zero",
                    TimeZone = "Africa/Cairo",
                },
                new Branch
                {
                    Id = branchIds[1049],
                    TenantId = tenantId,
                    BusinessUnitId = buId,
                    Name = "Branch Last",
                    TimeZone = "UTC",
                },
                new Branch
                {
                    Id = branchIds[500],
                    TenantId = otherTenantId,
                    BusinessUnitId = buId,
                    Name = "Foreign Branch",
                }
            );

        db.Set<Department>()
            .AddRange(
                new Department
                {
                    Id = deptIds[0],
                    TenantId = tenantId,
                    BranchId = branchIds[0],
                    Code = "D0",
                    Name = "Dept Zero",
                    NameEn = "Dept Zero EN",
                    NameAr = "قسم صفر",
                    IsActive = true,
                },
                new Department
                {
                    Id = deptIds[1049],
                    TenantId = tenantId,
                    BranchId = branchIds[1049],
                    Code = "D1049",
                    Name = "Dept Last",
                    NameEn = "Dept Last EN",
                    NameAr = "قسم أخير",
                    IsActive = true,
                }
            );
        await db.SaveChangesAsync();

        var branchRepo = new BranchRepository(db);
        var branchReader = new BranchReader(branchRepo);
        var deptRepo = new DepartmentRepository(db);
        var deptReader = new DepartmentReader(deptRepo);

        var resolvedBranches = await branchReader.GetByIdsAsync(
            tenantId,
            branchIds,
            CancellationToken.None
        );
        var resolvedDepts = await deptReader.GetByIdsAsync(
            tenantId,
            deptIds,
            CancellationToken.None
        );

        resolvedBranches.Count.Should().Be(2);
        resolvedBranches[branchIds[0]].Name.Should().Be("Branch Zero");
        resolvedBranches[branchIds[1049]].Name.Should().Be("Branch Last");
        resolvedBranches.Should().NotContainKey(branchIds[500]);

        resolvedDepts.Count.Should().Be(2);
        resolvedDepts[deptIds[0]].NameEn.Should().Be("Dept Zero EN");
        resolvedDepts[deptIds[1049]].NameEn.Should().Be("Dept Last EN");
    }
}
