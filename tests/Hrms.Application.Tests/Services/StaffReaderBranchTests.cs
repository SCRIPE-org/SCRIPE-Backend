using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Hrms.Domain.Entities;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Hrms.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hrms.Application.Tests.Services;

/// <summary>
/// Verifies <see cref="StaffReader.GetAssignedOrganizationUnitIdsForUserAsync"/> (<c>RP-11</c>) across
/// AES-GCM encrypted assignments, raw GUID assignments, expiration/deletion fences, and tenant isolation.
/// </summary>
public sealed class StaffReaderBranchTests
{
    [Fact]
    public async Task GetAssignedOrganizationUnitIdsForUserAsync_ResolvesEncryptedAndRawUnits_EnforcingValidityAndTenantScope()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var identityUserId = Guid.NewGuid();
        var encryptedBranchId = Guid.NewGuid();
        var rawGuidBranchId = Guid.NewGuid();
        var expiredBranchId = Guid.NewGuid();
        var foreignBranchId = Guid.NewGuid();

        var idEncryption = new IdEncryptionService(
            Options.Create(
                new IdEncryptionOptions
                {
                    Key = "test-strong-encryption-key-material-32bytes!",
                    RejectPlaceholderKeysInProduction = false,
                }
            )
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var dbOptions = new DbContextOptionsBuilder<SqlServerHrmsDbContext>()
            .UseInMemoryDatabase($"hrms-staff-branch-{Guid.NewGuid():N}")
            .Options;

        await using var db = new SqlServerHrmsDbContext(
            dbOptions,
            new DatabaseOptions(),
            currentUser
        );

        var activeStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            IdentityUserId = identityUserId,
            FirstName = "Tarek",
            LastName = "Coach",
            IsActive = true,
        };
        var foreignStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = otherTenantId,
            IdentityUserId = identityUserId,
            FirstName = "Foreign",
            LastName = "Coach",
            IsActive = true,
        };
        var inactiveStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            IdentityUserId = identityUserId,
            FirstName = "Inactive",
            LastName = "Coach",
            IsActive = false,
        };
        db.StaffMembers.AddRange(activeStaff, foreignStaff, inactiveStaff);

        var utcNow = DateTime.UtcNow;
        db.StaffAssignments.AddRange(
            // Encrypted StaffMemberId + Encrypted OrganizationUnitId (API command pattern)
            new StaffAssignment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = idEncryption.Encrypt(activeStaff.Id),
                OrganizationUnitId = idEncryption.Encrypt(encryptedBranchId),
                AssignmentType = "Branch",
                ValidFrom = utcNow.AddDays(-10),
                ValidTo = utcNow.AddDays(30),
            },
            // Plain GUID strings (legacy / seeded pattern)
            new StaffAssignment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = activeStaff.Id.ToString("D"),
                OrganizationUnitId = rawGuidBranchId.ToString("D"),
                AssignmentType = "Branch",
                ValidFrom = utcNow.AddDays(-5),
                ValidTo = null,
            },
            // Unparseable org code (e.g. seeded department string) safely ignored
            new StaffAssignment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = activeStaff.Id.ToString("D"),
                OrganizationUnitId = "ORG-ACFC-FOOTBALL-ACADEMY",
                AssignmentType = "PrimaryDepartment",
                ValidFrom = utcNow.AddDays(-5),
            },
            // Expired assignment must be ignored
            new StaffAssignment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = activeStaff.Id.ToString("D"),
                OrganizationUnitId = idEncryption.Encrypt(expiredBranchId),
                AssignmentType = "Branch",
                ValidFrom = utcNow.AddDays(-30),
                ValidTo = utcNow.AddDays(-1),
            },
            // Assignment belonging to inactive staff record must be ignored
            new StaffAssignment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = inactiveStaff.Id.ToString("D"),
                OrganizationUnitId = Guid.NewGuid().ToString("D"),
                AssignmentType = "Branch",
                ValidFrom = utcNow.AddDays(-10),
            },
            // Cross-tenant assignment must be isolated
            new StaffAssignment
            {
                Id = Guid.NewGuid(),
                TenantId = otherTenantId,
                StaffMemberId = foreignStaff.Id.ToString("D"),
                OrganizationUnitId = foreignBranchId.ToString("D"),
                AssignmentType = "Branch",
                ValidFrom = utcNow.AddDays(-10),
            }
        );

        await db.SaveChangesAsync();

        var reader = new StaffReader(
            new StaffMemberRepository(db),
            new StaffAssignmentRepository(db),
            idEncryption
        );

        var assignedUnits = await reader.GetAssignedOrganizationUnitIdsForUserAsync(
            tenantId,
            identityUserId
        );

        assignedUnits.Should().BeEquivalentTo([encryptedBranchId, rawGuidBranchId]);
    }
}
