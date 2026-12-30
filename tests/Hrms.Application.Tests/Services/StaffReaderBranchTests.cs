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

        await using var db = CreateDbContext(tenantId);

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
            CreateUserReader(tenantId, identityUserId),
            new StaffAssignmentRepository(db),
            idEncryption
        );

        var assignedUnits = await reader.GetAssignedOrganizationUnitIdsForUserAsync(
            tenantId,
            identityUserId
        );

        assignedUnits.Should().BeEquivalentTo([encryptedBranchId, rawGuidBranchId]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OperationalScopes_DenyAnUnverifiedUserOrAnEligibleUserWithDuplicateStaffLinks(
        bool eligibleWithDuplicateStaff
    )
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var managerUserId = Guid.NewGuid();
        var peerUserId = Guid.NewGuid();
        var manager = CreateStaff(tenantId, managerUserId);
        var staff = CreateStaff(tenantId, userId, branchId, departmentId, manager.Id);
        var peer = CreateStaff(tenantId, peerUserId, branchId, departmentId, staff.Id);
        await using var db = CreateDbContext(tenantId);
        db.StaffMembers.AddRange(staff, manager, peer);
        if (eligibleWithDuplicateStaff)
        {
            db.StaffMembers.Add(CreateStaff(tenantId, userId));
        }
        await db.SaveChangesAsync();

        var userReader = eligibleWithDuplicateStaff
            ? CreateUserReader(tenantId, userId, managerUserId, peerUserId)
            : CreateUserReader(tenantId, managerUserId, peerUserId);
        var reader = new StaffReader(new StaffMemberRepository(db), userReader);

        (await reader.GetActiveStaffIdForUserAsync(tenantId, userId)).Should().BeNull();
        (await reader.GetAssignedOrganizationUnitIdsForUserAsync(tenantId, userId))
            .Should()
            .BeEmpty();
        (await reader.GetAssignedDepartmentIdsForUserAsync(tenantId, userId)).Should().BeEmpty();
        (await reader.GetManagerUserIdForUserAsync(tenantId, userId)).Should().BeNull();
        (await reader.GetSubordinateUserIdsAsync(tenantId, userId)).Should().BeEmpty();
        (await reader.GetColleagueUserIdsInSameBranchesAsync(tenantId, userId)).Should().BeEmpty();
        (await reader.GetColleagueUserIdsInSameDepartmentsAsync(tenantId, userId))
            .Should()
            .BeEmpty();

        var summary = await reader.GetByIdAsync(tenantId, staff.Id);
        summary.IsSuccess.Should().BeTrue();
        summary.Value.IdentityUserId.Should().BeNull();
    }

    [Fact]
    public async Task ReportingAndColleagueScopes_OnlyProjectEligibleAccountsWithUniqueTenantStaffLinks()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var managerUserId = Guid.NewGuid();
        var peerUserId = Guid.NewGuid();
        var assignedPeerUserId = Guid.NewGuid();
        var nestedUserId = Guid.NewGuid();
        var unverifiedUserId = Guid.NewGuid();
        var duplicatedUserId = Guid.NewGuid();
        var manager = CreateStaff(tenantId, managerUserId, branchId, departmentId);
        var peer = CreateStaff(tenantId, peerUserId, branchId, departmentId, manager.Id);
        var assignedPeer = CreateStaff(tenantId, assignedPeerUserId);
        var unlinkedReport = CreateStaff(tenantId, null, managerStaffId: manager.Id);
        await using var db = CreateDbContext(tenantId);
        db.StaffMembers.AddRange(
            manager,
            peer,
            assignedPeer,
            unlinkedReport,
            CreateStaff(tenantId, nestedUserId, managerStaffId: unlinkedReport.Id),
            CreateStaff(tenantId, unverifiedUserId, branchId, departmentId, manager.Id),
            CreateStaff(tenantId, duplicatedUserId, branchId, departmentId, manager.Id),
            CreateStaff(tenantId, duplicatedUserId),
            CreateStaff(Guid.NewGuid(), peerUserId)
        );
        db.StaffAssignments.Add(
            new StaffAssignment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = assignedPeer.Id.ToString("D"),
                OrganizationUnitId = branchId.ToString("D"),
                AssignmentType = "Branch",
                ValidFrom = DateTime.UtcNow.AddDays(-1),
            }
        );
        await db.SaveChangesAsync();

        var userReader = CreateUserReader(
            tenantId,
            managerUserId,
            peerUserId,
            assignedPeerUserId,
            nestedUserId,
            duplicatedUserId
        );
        var reader = new StaffReader(
            new StaffMemberRepository(db),
            userReader,
            new StaffAssignmentRepository(db)
        );

        (await reader.GetSubordinateUserIdsAsync(tenantId, managerUserId, maxDepth: 2))
            .Should()
            .BeEquivalentTo([peerUserId, nestedUserId]);
        (await reader.GetColleagueUserIdsInSameBranchesAsync(tenantId, managerUserId))
            .Should()
            .BeEquivalentTo([peerUserId, assignedPeerUserId]);
        (await reader.GetColleagueUserIdsInSameDepartmentsAsync(tenantId, managerUserId))
            .Should()
            .BeEquivalentTo([peerUserId]);
        (await reader.GetManagerUserIdForUserAsync(tenantId, peerUserId))
            .Should()
            .Be(managerUserId);
        (await reader.GetActiveStaffIdForUserAsync(tenantId, managerUserId))
            .Should()
            .Be(manager.Id);
        var summary = await reader.GetByIdAsync(tenantId, peer.Id);
        summary.IsSuccess.Should().BeTrue();
        summary.Value.IdentityUserId.Should().Be(peerUserId);

        await userReader
            .Received(1)
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids.Count == 4
                    && ids.Contains(duplicatedUserId)
                    && ids.Contains(peerUserId)
                    && ids.Contains(nestedUserId)
                    && ids.Contains(unverifiedUserId)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ManagerScope_ExcludesUnverifiedOrMultiplyLinkedManagerAccount(
        bool eligibleWithDuplicateStaff
    )
    {
        var tenantId = Guid.NewGuid();
        var callerUserId = Guid.NewGuid();
        var managerUserId = Guid.NewGuid();
        var manager = CreateStaff(tenantId, managerUserId);
        var caller = CreateStaff(tenantId, callerUserId, managerStaffId: manager.Id);
        await using var db = CreateDbContext(tenantId);
        db.StaffMembers.AddRange(manager, caller);
        if (eligibleWithDuplicateStaff)
        {
            db.StaffMembers.Add(CreateStaff(tenantId, managerUserId));
        }
        await db.SaveChangesAsync();

        var userReader = eligibleWithDuplicateStaff
            ? CreateUserReader(tenantId, callerUserId, managerUserId)
            : CreateUserReader(tenantId, callerUserId);
        var reader = new StaffReader(new StaffMemberRepository(db), userReader);

        (await reader.GetActiveStaffIdForUserAsync(tenantId, callerUserId)).Should().Be(caller.Id);
        (await reader.GetManagerUserIdForUserAsync(tenantId, callerUserId)).Should().BeNull();
    }

    [Theory]
    [InlineData("reports")]
    [InlineData("branches")]
    [InlineData("departments")]
    public async Task Scope_DoesNotReturnUserWhenLinkMovesDuringQualification(string scope)
    {
        var tenantId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var peerId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var manager = CreateStaff(tenantId, managerId, branchId, departmentId);
        var peer = CreateStaff(tenantId, peerId, branchId, departmentId, manager.Id);
        var replacement = CreateStaff(tenantId, null);
        await using var db = CreateDbContext(tenantId);
        db.StaffMembers.AddRange(manager, peer, replacement);
        await db.SaveChangesAsync();
        var userReader = Substitute.For<IUserReader>();
        userReader
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async call =>
            {
                var ids = call.Arg<IReadOnlyCollection<Guid>>();
                if (ids.Contains(peerId))
                {
                    peer.IdentityUserId = null;
                    replacement.IdentityUserId = peerId;
                    await db.SaveChangesAsync();
                }
                return (IReadOnlySet<Guid>)ids.ToHashSet();
            });
        var reader = new StaffReader(new StaffMemberRepository(db), userReader);
        var result = scope switch
        {
            "reports" => await reader.GetSubordinateUserIdsAsync(tenantId, managerId),
            "branches" => await reader.GetColleagueUserIdsInSameBranchesAsync(tenantId, managerId),
            _ => await reader.GetColleagueUserIdsInSameDepartmentsAsync(tenantId, managerId),
        };
        Assert.DoesNotContain(peerId, result);
    }

    [Fact]
    public async Task Subordinates_UseCapturedHierarchyWhenReportMovesDuringIdentityQualification()
    {
        var tenantId = Guid.NewGuid();
        var managerUserId = Guid.NewGuid();
        var childUserId = Guid.NewGuid();
        var nestedUserId = Guid.NewGuid();
        var manager = CreateStaff(tenantId, managerUserId);
        var child = CreateStaff(tenantId, childUserId, managerStaffId: manager.Id);
        var nested = CreateStaff(tenantId, nestedUserId, managerStaffId: child.Id);
        await using var db = CreateDbContext(tenantId);
        db.StaffMembers.AddRange(manager, child, nested);
        await db.SaveChangesAsync();
        var userReader = Substitute.For<IUserReader>();
        userReader
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async call =>
            {
                var ids = call.Arg<IReadOnlyCollection<Guid>>();
                if (ids.Contains(nestedUserId))
                {
                    nested.DirectManagerId = null;
                    await db.SaveChangesAsync();
                }
                return (IReadOnlySet<Guid>)ids.ToHashSet();
            });
        var reader = new StaffReader(new StaffMemberRepository(db), userReader);
        var result = await reader.GetSubordinateUserIdsAsync(tenantId, managerUserId, maxDepth: 2);
        Assert.Contains(childUserId, result);
        Assert.Contains(nestedUserId, result);
        Assert.Null(nested.DirectManagerId);
    }

    private static SqlServerHrmsDbContext CreateDbContext(Guid tenantId)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        var options = new DbContextOptionsBuilder<SqlServerHrmsDbContext>()
            .UseInMemoryDatabase($"hrms-staff-branch-{Guid.NewGuid():N}")
            .Options;
        return new SqlServerHrmsDbContext(options, new DatabaseOptions(), currentUser);
    }

    private static IUserReader CreateUserReader(Guid tenantId, params Guid[] eligibleUserIds)
    {
        var eligibleUsers = eligibleUserIds.ToHashSet();
        var userReader = Substitute.For<IUserReader>();
        userReader
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                (IReadOnlySet<Guid>)
                    call.Arg<IReadOnlyCollection<Guid>>().Where(eligibleUsers.Contains).ToHashSet()
            );
        return userReader;
    }

    private static StaffMember CreateStaff(
        Guid tenantId,
        Guid? userId,
        Guid? branchId = null,
        Guid? departmentId = null,
        Guid? managerStaffId = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            IdentityUserId = userId,
            HomeBranchId = branchId,
            PrimaryDepartmentId = departmentId,
            DirectManagerId = managerStaffId,
            FirstName = "Staff",
            LastName = "Member",
            IsActive = true,
        };
}
