using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Security;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Academy.Application.Tests.Integrity;

public class OperationalBranchSecurityTests
{
    private static PostgreSqlAcademyDbContext CreateInMemoryDb(ICurrentUser? currentUser = null)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
            currentUser
        );
    }

    [Fact]
    public void AssignmentGuard_BlanketProgramPermissionsWithoutSessionViewAll_IsAssignmentRestricted()
    {
        var tenantId = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.TenantId.Returns(tenantId);
        user.CanAccessTenant(tenantId).Returns(true);
        user.IsSystemProtectedAdmin.Returns(false);
        user.HasPermission("academy-programs.create").Returns(true);
        user.HasPermission("academy-sessions.view").Returns(true);
        user.HasPermission(SessionAccessPolicy.ViewAll).Returns(false);
        user.PermissionScopes.Returns(new Dictionary<string, string>());

        using var db = CreateInMemoryDb();
        var guard = new AcademyAssignmentScopeGuard(
            db,
            user,
            Substitute.For<IPersonnelDirectoryReader>()
        );

        guard
            .IsAssignmentRestricted("academy-sessions.view", SessionAccessPolicy.ViewAll)
            .Should()
            .BeTrue(
                "Program/view grants without expanded view-all permission must stay restricted to assigned rosters"
            );
    }

    [Fact]
    public async Task AssignmentGuard_WithAssignedGroupCoachRecord_AllowsAssignedGroupAndDeniesUnassigned()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var assignedGroupId = Guid.NewGuid();
        var otherGroupId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(userId);
        user.TenantId.Returns(tenantId);
        user.CanAccessTenant(tenantId).Returns(true);
        user.IsSystemProtectedAdmin.Returns(false);

        await using var db = CreateInMemoryDb(user);
        db.GroupCoaches.Add(
            new TrainingGroupCoach
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                GroupId = assignedGroupId,
                StaffMemberId = staffId,
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var staffReader = Substitute.For<IPersonnelDirectoryReader>();
        staffReader
            .GetActivePersonnelIdForUserAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(staffId);
        var guard = new AcademyAssignmentScopeGuard(db, user, staffReader);

        (await guard.IsAssignedCoachForGroupAsync(tenantId, assignedGroupId))
            .Should()
            .BeTrue("Explicit active group coach assignment grants access to that group");
        (await guard.IsAssignedCoachForGroupAsync(tenantId, otherGroupId))
            .Should()
            .BeFalse("Unassigned groups remain denied fail-closed");
    }

    [Fact]
    public void AssignmentGuard_WithAllBranchesExpansionScope_IsNotAssignmentRestricted()
    {
        var tenantId = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.TenantId.Returns(tenantId);
        user.CanAccessTenant(tenantId).Returns(true);
        user.IsSystemProtectedAdmin.Returns(false);
        user.HasPermission("academy-sessions.view").Returns(true);
        user.HasPermission(SessionAccessPolicy.ViewAll).Returns(true);
        user.PermissionScopes.Returns(
            new Dictionary<string, string>
            {
                ["academy-sessions.view"] = "all",
                [SessionAccessPolicy.ViewAll] = "all",
            }
        );

        using var db = CreateInMemoryDb();
        var guard = new AcademyAssignmentScopeGuard(
            db,
            user,
            Substitute.For<IPersonnelDirectoryReader>()
        );

        guard
            .IsAssignmentRestricted("academy-sessions.view", SessionAccessPolicy.ViewAll)
            .Should()
            .BeFalse(
                "Explicit server-resolved expansion grant with all scope lifts assignment restriction"
            );
    }

    [Fact]
    public async Task AssignmentGuard_CrossTenantAccess_StrictlyRejectedFailClosed()
    {
        var targetTenantId = Guid.NewGuid();
        var targetGroupId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(userId);
        user.CanAccessTenant(targetTenantId).Returns(false);
        user.IsSuperAdmin.Returns(true);

        await using var db = CreateInMemoryDb();
        var staffReader = Substitute.For<IPersonnelDirectoryReader>();
        staffReader
            .GetActivePersonnelIdForUserAsync(targetTenantId, userId, Arg.Any<CancellationToken>())
            .Returns(Guid.NewGuid());
        var guard = new AcademyAssignmentScopeGuard(db, user, staffReader);

        (await guard.IsAssignedCoachForGroupAsync(targetTenantId, targetGroupId))
            .Should()
            .BeFalse(
                "Cross-tenant access must strictly fail closed even if super admin claim is set"
            );
    }
}
