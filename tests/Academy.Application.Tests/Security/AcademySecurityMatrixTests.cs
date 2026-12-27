using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Providers;
using Academy.Infrastructure.Security;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Academy.Application.Tests.Security;

public class AcademySecurityMatrixTests
{
    private readonly AcademyPermissionProvider _permissionProvider = new();

    private ICurrentUser CreatePersonaUser(
        string roleCode,
        Guid tenantId,
        Guid? homeBranchId = null
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.IsOperationalUser.Returns(true);
        user.TenantId.Returns(tenantId);
        user.CanAccessTenant(tenantId).Returns(true);
        user.CanAccessTenant(Arg.Is<Guid>(g => g != tenantId)).Returns(false);
        user.IsSystemProtectedUser.Returns(false);
        user.Roles.Returns(new List<string> { roleCode });
        user.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        user.PermissionScopes.Returns(new Dictionary<string, string>());

        if (AcademyRoleTemplateCatalog.RolePermissions.TryGetValue(roleCode, out var permissions))
        {
            user.HasPermission(Arg.Any<string>())
                .Returns(callInfo =>
                {
                    var perm = callInfo.Arg<string>();
                    return permissions.Contains(perm);
                });
        }
        else
        {
            user.HasPermission(Arg.Any<string>()).Returns(false);
        }

        return user;
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 1. Persona-based PBAC Authorization Verification
    // ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Persona_Coach_HasOnlyAssignedDeliveryPermissions_DeniedIntakeAndFinance()
    {
        var tenantId = Guid.NewGuid();
        var coach = CreatePersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId);

        // Positive grants
        coach.HasPermission("academy-sessions.view").Should().BeTrue();
        coach.HasPermission("academy-attendance.view").Should().BeTrue();
        coach.HasPermission("academy-attendance.record").Should().BeTrue();
        coach.HasPermission("academy-groups.view").Should().BeTrue();
        coach.HasPermission("academy-assessments.record").Should().BeTrue();

        // Negative security denials
        coach.HasPermission("academy-programs.create").Should().BeFalse();
        coach.HasPermission("academy-programs.delete").Should().BeFalse();
        coach.HasPermission("academy-enrollments.create").Should().BeFalse();
        coach.HasPermission("academy-enrollments.cancel").Should().BeFalse();
        coach.HasPermission("academy-trials.review").Should().BeFalse();
        coach.HasPermission("academy-locations.delete").Should().BeFalse();
        coach.HasPermission("academy-safeguarding.view").Should().BeFalse();
    }

    [Fact]
    public void Persona_HeadCoach_HasTrialReviewAndAssessment_DeniedPayerFinance()
    {
        var tenantId = Guid.NewGuid();
        var headCoach = CreatePersonaUser(AcademyRoleTemplateCatalog.HeadCoach, tenantId);

        // Positive grants
        headCoach.HasPermission("academy-trials.view").Should().BeTrue();
        headCoach.HasPermission("academy-trials.review").Should().BeTrue();
        headCoach.HasPermission("academy-groups.create").Should().BeTrue();
        headCoach.HasPermission("academy-groups.update").Should().BeTrue();
        headCoach.HasPermission("academy-sessions.create").Should().BeTrue();
        headCoach.HasPermission("academy-attendance.override").Should().BeTrue();

        // Negative security denials
        headCoach.HasPermission("academy-enrollments.cancel").Should().BeFalse();
        headCoach.HasPermission("academy-programs.delete").Should().BeFalse();
        headCoach.HasPermission("academy-locations.delete").Should().BeFalse();
        headCoach.HasPermission("academy-safeguarding.view").Should().BeFalse();
    }

    [Fact]
    public void Persona_AcademyUser_HasIntakeAndEnrollment_DeniedProgramDeletionAndTrialReview()
    {
        var tenantId = Guid.NewGuid();
        var operationalUser = CreatePersonaUser(AcademyRoleTemplateCatalog.AcademyUser, tenantId);

        // Positive grants
        operationalUser.HasPermission("academy-overview.view").Should().BeTrue();
        operationalUser.HasPermission("academy-programs.create").Should().BeTrue();
        operationalUser.HasPermission("academy-programs.update").Should().BeTrue();
        operationalUser.HasPermission("academy-enrollments.create").Should().BeTrue();
        operationalUser.HasPermission("academy-enrollments.update").Should().BeTrue();
        operationalUser.HasPermission("academy-enrollments.transfer").Should().BeTrue();

        // Negative security denials: Technical trial review is reserved for coaches/technical director
        operationalUser.HasPermission("academy-trials.review").Should().BeFalse();
        operationalUser.HasPermission("academy-programs.delete").Should().BeFalse();
        operationalUser.HasPermission("academy-locations.delete").Should().BeFalse();
        operationalUser.HasPermission("academy-safeguarding.view").Should().BeFalse();
    }

    [Fact]
    public void Persona_AcademyDirector_HasFullOperationalAuthority_DeniedPlatformManagement()
    {
        var tenantId = Guid.NewGuid();
        var director = CreatePersonaUser(AcademyRoleTemplateCatalog.AcademyDirector, tenantId);

        // Positive grants
        director.HasPermission("academy-overview.view").Should().BeTrue();
        director.HasPermission("academy-programs.delete").Should().BeTrue();
        director.HasPermission("academy-trials.review").Should().BeTrue();
        director.HasPermission("academy-enrollments.cancel").Should().BeTrue();
        director.HasPermission("academy-locations.delete").Should().BeTrue();
        director.HasPermission("academy-safeguarding.view").Should().BeTrue();

        // Negative security denials: Cannot perform platform management
        director.HasPermission("tenancy.tenants.create").Should().BeFalse();
        director.HasPermission("system.maintenance.execute").Should().BeFalse();
    }

    [Fact]
    public void Persona_FinanceOperator_HasLedgerAndBilling_DeniedPrivateCoachingAndTrials()
    {
        var tenantId = Guid.NewGuid();
        var finance = CreatePersonaUser(AcademyRoleTemplateCatalog.FinanceOperator, tenantId);

        // Positive grants
        finance.HasPermission("academy-overview.view").Should().BeTrue();
        finance.HasPermission("academy-programs.view").Should().BeTrue();
        finance.HasPermission("academy-offerings.view").Should().BeTrue();
        finance.HasPermission("academy-enrollments.view").Should().BeTrue();

        // Negative security denials
        finance.HasPermission("academy-assessments.record").Should().BeFalse();
        finance.HasPermission("academy-assessments.update").Should().BeFalse();
        finance.HasPermission("academy-trials.review").Should().BeFalse();
        finance.HasPermission("academy-sessions.create").Should().BeFalse();
        finance.HasPermission("academy-attendance.record").Should().BeFalse();
        finance.HasPermission("academy-safeguarding.view").Should().BeFalse();
    }

    [Fact]
    public void Persona_SpecialistStaff_HasAssessmentsAndSessions_DeniedIntakeAndPrograms()
    {
        var tenantId = Guid.NewGuid();
        var specialist = CreatePersonaUser(AcademyRoleTemplateCatalog.SpecialistStaff, tenantId);

        // Positive grants
        specialist.HasPermission("academy-sessions.view").Should().BeTrue();
        specialist.HasPermission("academy-sessions.view-all").Should().BeTrue();
        specialist.HasPermission("academy-attendance.view").Should().BeTrue();
        specialist.HasPermission("academy-assessments.record").Should().BeTrue();

        // Negative security denials
        specialist.HasPermission("academy-programs.create").Should().BeFalse();
        specialist.HasPermission("academy-enrollments.create").Should().BeFalse();
        specialist.HasPermission("academy-trials.review").Should().BeFalse();
        specialist.HasPermission("academy-safeguarding.view").Should().BeFalse();
    }

    [Fact]
    public async Task Persona_TenantUser_HasCompleteAcademyDelegation_DeniedCrossTenantAccess()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var operationalUser = CreatePersonaUser(AcademyRoleTemplateCatalog.TenantUser, tenantId);

        // Within own tenant: has operational management permissions
        operationalUser.HasPermission("academy-overview.view").Should().BeTrue();
        operationalUser.HasPermission("academy-programs.create").Should().BeTrue();
        operationalUser.HasPermission("academy-safeguarding.view").Should().BeTrue();

        // Cross-tenant access is strictly denied fail-closed by scope guard
        await using var db = CreateInMemoryDb(operationalUser);
        var staffReader = Substitute.For<IPersonnelDirectoryReader>();
        var guard = new AcademyAssignmentScopeGuard(db, operationalUser, staffReader);
        (await guard.GetCurrentStaffMemberIdAsync(foreignTenantId))
            .Should()
            .BeNull("Tenant User cannot resolve staff identity across a foreign tenant boundary");
    }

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

    private static ICurrentUser CreateStaffPersonaUser(string roleCode, Guid tenantId, Guid userId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(userId);
        user.IsOperationalUser.Returns(true);
        user.TenantId.Returns(tenantId);
        user.CanAccessTenant(tenantId).Returns(true);
        user.CanAccessTenant(Arg.Is<Guid>(g => g != tenantId)).Returns(false);
        user.IsSystemProtectedUser.Returns(false);
        user.Roles.Returns(new List<string> { roleCode });
        user.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        user.PermissionScopes.Returns(new Dictionary<string, string>());

        if (AcademyRoleTemplateCatalog.RolePermissions.TryGetValue(roleCode, out var permissions))
        {
            user.HasPermission(Arg.Any<string>())
                .Returns(callInfo => permissions.Contains(callInfo.Arg<string>()));
        }
        else
        {
            user.HasPermission(Arg.Any<string>()).Returns(false);
        }

        return user;
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 2. AcademyAssignmentScopeGuard & Cross-Tenant Fail-Closed Verification
    // ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task AssignmentScopeGuard_CrossTenantAccess_StrictlyRejectedFailClosed()
    {
        var userTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var director = CreateStaffPersonaUser(
            AcademyRoleTemplateCatalog.AcademyDirector,
            userTenantId,
            userId
        );

        await using var db = CreateInMemoryDb(director);
        var staffReader = Substitute.For<IPersonnelDirectoryReader>();
        staffReader
            .GetActivePersonnelIdForUserAsync(Arg.Any<Guid>(), userId, Arg.Any<CancellationToken>())
            .Returns(Guid.NewGuid());
        var guard = new AcademyAssignmentScopeGuard(db, director, staffReader);

        (await guard.GetCurrentStaffMemberIdAsync(targetTenantId))
            .Should()
            .BeNull("Cross-tenant staff lookups must be rejected fail-closed");
        (await guard.IsAssignedCoachForGroupAsync(targetTenantId, Guid.NewGuid()))
            .Should()
            .BeFalse("Cross-tenant group assignment checks must be rejected fail-closed");
    }

    [Fact]
    public async Task AssignmentScopeGuard_CoachAccessingUnassignedGroup_IsRejectedFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var assignedGroupId = Guid.NewGuid();
        var unassignedGroupId = Guid.NewGuid();

        var coach = CreateStaffPersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId, userId);

        await using var db = CreateInMemoryDb(coach);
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
        var guard = new AcademyAssignmentScopeGuard(db, coach, staffReader);

        (await guard.IsAssignedCoachForGroupAsync(tenantId, assignedGroupId))
            .Should()
            .BeTrue("Coach can access explicitly assigned training group");
        (await guard.IsAssignedCoachForGroupAsync(tenantId, unassignedGroupId))
            .Should()
            .BeFalse("Coach cannot access unassigned training group");
    }

    [Fact]
    public void AssignmentScopeGuard_SupervisorWithViewAllPermission_IsNotAssignmentRestricted()
    {
        var tenantId = Guid.NewGuid();
        var headCoach = CreateStaffPersonaUser(
            AcademyRoleTemplateCatalog.HeadCoach,
            tenantId,
            Guid.NewGuid()
        );
        headCoach.PermissionScopes.Returns(
            new Dictionary<string, string>
            {
                [SessionAccessPolicy.View] = "all_branches",
                [SessionAccessPolicy.ViewAll] = "all_branches",
            }
        );

        using var db = CreateInMemoryDb(headCoach);
        var guard = new AcademyAssignmentScopeGuard(
            db,
            headCoach,
            Substitute.For<IPersonnelDirectoryReader>()
        );

        guard
            .IsAssignmentRestricted("academy-sessions.view", SessionAccessPolicy.ViewAll)
            .Should()
            .BeFalse("Head Coach with academy-sessions.view-all bypasses assignment restriction");

        var coach = CreateStaffPersonaUser(
            AcademyRoleTemplateCatalog.Coach,
            tenantId,
            Guid.NewGuid()
        );
        var coachGuard = new AcademyAssignmentScopeGuard(
            db,
            coach,
            Substitute.For<IPersonnelDirectoryReader>()
        );
        coachGuard
            .IsAssignmentRestricted("academy-sessions.view", SessionAccessPolicy.ViewAll)
            .Should()
            .BeTrue("Standard Coach remains restricted to assigned sessions and groups");
    }

    [Fact]
    public void AssignmentScopeGuard_OmittedOrNullPermissionScopes_FollowsTenantDefaultAndExplicitOwnOverrides()
    {
        var tenantId = Guid.NewGuid();
        using var db = CreateInMemoryDb();
        var staffReader = Substitute.For<IPersonnelDirectoryReader>();

        var scopeMaps = new IReadOnlyDictionary<string, string>[]
        {
            new Dictionary<string, string>(),
            null!,
        };

        var expandedRoles = new[]
        {
            AcademyRoleTemplateCatalog.TenantUser,
            AcademyRoleTemplateCatalog.AcademyDirector,
            AcademyRoleTemplateCatalog.AcademyUser,
            AcademyRoleTemplateCatalog.HeadCoach,
            AcademyRoleTemplateCatalog.SpecialistStaff,
        };

        foreach (var permissionScopes in scopeMaps)
        {
            foreach (var roleCode in expandedRoles)
            {
                var actor = CreateStaffPersonaUser(roleCode, tenantId, Guid.NewGuid());
                actor.PermissionScopes.Returns(permissionScopes);
                var guard = new AcademyAssignmentScopeGuard(db, actor, staffReader);

                guard
                    .IsAssignmentRestricted("academy-sessions.view", SessionAccessPolicy.ViewAll)
                    .Should()
                    .BeFalse(
                        $"{roleCode} with omitted/null PermissionScopes should not be assignment-restricted for academy-sessions.view"
                    );
                guard
                    .IsAssignmentRestricted("academy-groups.view", SessionAccessPolicy.ViewAll)
                    .Should()
                    .BeFalse(
                        $"{roleCode} with omitted/null PermissionScopes should not be assignment-restricted for academy-groups.view"
                    );
            }

            var finance = CreateStaffPersonaUser(
                AcademyRoleTemplateCatalog.FinanceOperator,
                tenantId,
                Guid.NewGuid()
            );
            finance.PermissionScopes.Returns(permissionScopes);
            var financeGuard = new AcademyAssignmentScopeGuard(db, finance, staffReader);

            financeGuard
                .IsAssignmentRestricted("academy-enrollments.view", expansionPermission: null)
                .Should()
                .BeFalse(
                    "FinanceOperator with omitted/null PermissionScopes is branch-scoped without coach assignment lock"
                );
            financeGuard
                .IsAssignmentRestricted("academy-overview.view", expansionPermission: null)
                .Should()
                .BeFalse(
                    "FinanceOperator with omitted/null PermissionScopes can view tenant overview metrics"
                );

            var coach = CreateStaffPersonaUser(
                AcademyRoleTemplateCatalog.Coach,
                tenantId,
                Guid.NewGuid()
            );
            coach.PermissionScopes.Returns(permissionScopes);
            var coachGuard = new AcademyAssignmentScopeGuard(db, coach, staffReader);

            coachGuard
                .IsAssignmentRestricted("academy-sessions.view", SessionAccessPolicy.ViewAll)
                .Should()
                .BeTrue("Coach without academy-sessions.view-all stays assignment-restricted");
            coachGuard
                .IsAssignmentRestricted("academy-groups.view")
                .Should()
                .BeTrue(
                    "Coach without academy-sessions.view-all stays group-assignment-restricted"
                );
        }

        var directorOwnPerm = CreateStaffPersonaUser(
            AcademyRoleTemplateCatalog.AcademyDirector,
            tenantId,
            Guid.NewGuid()
        );
        directorOwnPerm.PermissionScopes.Returns(
            new Dictionary<string, string> { ["academy-groups.view"] = "own" }
        );
        new AcademyAssignmentScopeGuard(db, directorOwnPerm, staffReader)
            .IsAssignmentRestricted("academy-groups.view")
            .Should()
            .BeTrue(
                "Explicit 'own' override on primary permission restricts caller to assigned groups"
            );

        var directorOwnExpansion = CreateStaffPersonaUser(
            AcademyRoleTemplateCatalog.AcademyDirector,
            tenantId,
            Guid.NewGuid()
        );
        directorOwnExpansion.PermissionScopes.Returns(
            new Dictionary<string, string> { [SessionAccessPolicy.ViewAll] = "own" }
        );
        new AcademyAssignmentScopeGuard(db, directorOwnExpansion, staffReader)
            .IsAssignmentRestricted("academy-groups.view", SessionAccessPolicy.ViewAll)
            .Should()
            .BeTrue(
                "Explicit 'own' override on expansion permission restricts caller to assigned groups"
            );

        var financeOwnPerm = CreateStaffPersonaUser(
            AcademyRoleTemplateCatalog.FinanceOperator,
            tenantId,
            Guid.NewGuid()
        );
        financeOwnPerm.PermissionScopes.Returns(
            new Dictionary<string, string> { ["academy-enrollments.view"] = "own" }
        );
        new AcademyAssignmentScopeGuard(db, financeOwnPerm, staffReader)
            .IsAssignmentRestricted("academy-enrollments.view", expansionPermission: null)
            .Should()
            .BeTrue(
                "Explicit 'own' override enforces assignment restriction even when expansionPermission is null"
            );
    }

    [Fact]
    public async Task AssignmentScopeGuard_CoachAccessingUnassignedAthlete_IsRejectedFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var assignedGroupId = Guid.NewGuid();
        var enrolledAthleteId = Guid.NewGuid();
        var otherGroupAthleteId = Guid.NewGuid();

        var coach = CreateStaffPersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId, userId);

        await using var db = CreateInMemoryDb(coach);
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
        db.GroupMemberships.Add(
            new GroupMembership
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                GroupId = assignedGroupId,
                AthleteId = enrolledAthleteId,
                EnrollmentId = Guid.NewGuid(),
                Status = GroupMembershipStatus.Active,
            }
        );
        await db.SaveChangesAsync();

        var staffReader = Substitute.For<IPersonnelDirectoryReader>();
        staffReader
            .GetActivePersonnelIdForUserAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(staffId);
        var guard = new AcademyAssignmentScopeGuard(db, coach, staffReader);

        (await guard.IsAssignedCoachForAthleteAsync(tenantId, enrolledAthleteId))
            .Should()
            .BeTrue("Coach can access athlete in assigned roster");
        (await guard.IsAssignedCoachForAthleteAsync(tenantId, otherGroupAthleteId))
            .Should()
            .BeFalse("Coach cannot access athlete from unassigned group");
    }

    [Fact]
    public async Task AssignmentScopeGuard_EmptyGuidIdentifiers_StrictlyFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var coach = CreateStaffPersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId, userId);

        await using var db = CreateInMemoryDb(coach);
        var staffReader = Substitute.For<IPersonnelDirectoryReader>();
        var guard = new AcademyAssignmentScopeGuard(db, coach, staffReader);

        (await guard.IsAssignedCoachForGroupAsync(tenantId, Guid.Empty))
            .Should()
            .BeFalse("Empty target group must fail closed");
        (await guard.IsAssignedCoachForAthleteAsync(tenantId, Guid.Empty))
            .Should()
            .BeFalse("Empty target athlete must fail closed");
        (await guard.GetCurrentStaffMemberIdAsync(Guid.Empty))
            .Should()
            .BeNull("Empty target tenant must fail closed");
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 3. Youth Safeguarding & Field-Level Security Verification
    // ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void YouthSafeguardingPolicy_CoachWithoutEmergencyOrSafeguarding_IsStrippedOfSensitiveFields()
    {
        var tenantId = Guid.NewGuid();
        var athlete = new YouthAthleteRecord(
            AthleteId: Guid.NewGuid(),
            FullName: "Ziad Ahmed",
            DateOfBirth: new DateOnly(2012, 5, 14),
            JerseyNumber: "10",
            AttendanceStatus: "Present",
            NationalId: "29801011234567",
            MedicalNotes: "Asthma - Inhaler in coach bag",
            GuardianName: "Ahmed Hassan",
            GuardianPhone: "+966501234567"
        );

        var coach = CreatePersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId);

        // General coaching view (not active session, no emergency)
        var sanitizedView = YouthSafeguardingPolicy.SanitizeForUser(
            athlete,
            coach,
            tenantId,
            isAssignedCoachForSession: false,
            hasEmergencyCarePurpose: false
        );

        sanitizedView.FullName.Should().Be("Ziad Ahmed");
        sanitizedView.JerseyNumber.Should().Be("10");

        // NationalId, MedicalNotes, and GuardianPhone MUST be stripped
        sanitizedView
            .NationalId.Should()
            .BeNull("National ID must be withheld from basic coaching view");
        sanitizedView
            .MedicalNotes.Should()
            .BeNull("Medical notes require active session or safeguarding grant");
        sanitizedView
            .GuardianPhone.Should()
            .BeNull("Guardian phone requires emergency care or intake grant");
        sanitizedView
            .GuardianName.Should()
            .Be("Ahmed Hassan", "Guardian name is visible for pickup verification");
    }

    [Fact]
    public void YouthSafeguardingPolicy_AssignedDeliveryCoachDuringSession_ReceivesMedicalNotesForSafety()
    {
        var tenantId = Guid.NewGuid();
        var athlete = new YouthAthleteRecord(
            AthleteId: Guid.NewGuid(),
            FullName: "Ziad Ahmed",
            DateOfBirth: new DateOnly(2012, 5, 14),
            JerseyNumber: "10",
            AttendanceStatus: "Present",
            NationalId: "29801011234567",
            MedicalNotes: "Asthma - Inhaler in coach bag",
            GuardianName: "Ahmed Hassan",
            GuardianPhone: "+966501234567"
        );

        var coach = CreatePersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId);

        // Active delivery session: coach has session role
        var sessionView = YouthSafeguardingPolicy.SanitizeForUser(
            athlete,
            coach,
            tenantId,
            isAssignedCoachForSession: true,
            hasEmergencyCarePurpose: false
        );

        // Medical alert is available to ensure child safety on the pitch
        sessionView
            .MedicalNotes.Should()
            .Be(
                "Asthma - Inhaler in coach bag",
                "Coach must see medical alerts during active delivery"
            );

        // NationalId and private phone remain withheld
        sessionView
            .NationalId.Should()
            .BeNull("Coach never receives National ID during routine delivery");
        sessionView
            .GuardianPhone.Should()
            .BeNull("Routine session does not expose private phone without emergency flag");
    }

    [Fact]
    public void YouthSafeguardingPolicy_AssignedCoachDuringEmergency_ReceivesGuardianEmergencyPhone()
    {
        var tenantId = Guid.NewGuid();
        var athlete = new YouthAthleteRecord(
            AthleteId: Guid.NewGuid(),
            FullName: "Ziad Ahmed",
            DateOfBirth: new DateOnly(2012, 5, 14),
            JerseyNumber: "10",
            AttendanceStatus: "Present",
            NationalId: "29801011234567",
            MedicalNotes: "Asthma - Inhaler in coach bag",
            GuardianName: "Ahmed Hassan",
            GuardianPhone: "+966501234567"
        );

        var coach = CreatePersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId);

        // Active session with emergency medical incident
        var emergencyView = YouthSafeguardingPolicy.SanitizeForUser(
            athlete,
            coach,
            tenantId,
            isAssignedCoachForSession: true,
            hasEmergencyCarePurpose: true
        );

        emergencyView.MedicalNotes.Should().Be("Asthma - Inhaler in coach bag");
        emergencyView
            .GuardianPhone.Should()
            .Be("+966501234567", "Emergency incident grants phone access to assigned coach");
        emergencyView.NationalId.Should().BeNull("Even in emergency, National ID remains withheld");
    }

    [Fact]
    public void YouthSafeguardingPolicy_AcademyDirectorAndUser_DoNotReceiveNationalIdByDefault()
    {
        var tenantId = Guid.NewGuid();
        var athlete = new YouthAthleteRecord(
            AthleteId: Guid.NewGuid(),
            FullName: "Mariam Youssef",
            DateOfBirth: new DateOnly(2014, 8, 20),
            JerseyNumber: "7",
            AttendanceStatus: "Present",
            NationalId: "31408201234567",
            MedicalNotes: "Peanut allergy",
            GuardianName: "Youssef Ibrahim",
            GuardianPhone: "+201012345678"
        );

        var director = CreatePersonaUser(AcademyRoleTemplateCatalog.AcademyDirector, tenantId);
        var operationalUser = CreatePersonaUser(AcademyRoleTemplateCatalog.AcademyUser, tenantId);

        var directorView = YouthSafeguardingPolicy.SanitizeForUser(athlete, director, tenantId);
        var userView = YouthSafeguardingPolicy.SanitizeForUser(athlete, operationalUser, tenantId);

        // Neither Director nor User receives government National ID without explicit compliance/PII grant
        directorView
            .NationalId.Should()
            .BeNull("National ID is withheld from Director by default");
        userView.NationalId.Should().BeNull("National ID is withheld from User by default");

        // Director has academy-safeguarding.view -> receives medical and guardian phone
        directorView.MedicalNotes.Should().Be("Peanut allergy");
        directorView.GuardianPhone.Should().Be("+201012345678");

        // User has academy-enrollments.manage -> receives guardian phone for intake
        userView.GuardianPhone.Should().Be("+201012345678");
    }

    [Fact]
    public void YouthSafeguardingPolicy_ComplianceDsrOfficer_ReceivesFullAuthorizedRecord()
    {
        var tenantId = Guid.NewGuid();
        var athlete = new YouthAthleteRecord(
            AthleteId: Guid.NewGuid(),
            FullName: "Mariam Youssef",
            DateOfBirth: new DateOnly(2014, 8, 20),
            JerseyNumber: "7",
            AttendanceStatus: "Present",
            NationalId: "31408201234567",
            MedicalNotes: "Peanut allergy",
            GuardianName: "Youssef Ibrahim",
            GuardianPhone: "+201012345678"
        );

        var complianceUser = Substitute.For<ICurrentUser>();
        complianceUser.TenantId.Returns(tenantId);
        complianceUser.CanAccessTenant(tenantId).Returns(true);
        complianceUser.HasPermission("compliance_dsr.view").Returns(true);
        complianceUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        var view = YouthSafeguardingPolicy.SanitizeForUser(athlete, complianceUser, tenantId);

        view.NationalId.Should().Be("31408201234567");
        view.MedicalNotes.Should().Be("Peanut allergy");
        view.GuardianPhone.Should().Be("+201012345678");
    }

    [Fact]
    public void YouthSafeguardingPolicy_CrossTenantCaller_FailsClosedWithRedactedData()
    {
        var userTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var athlete = new YouthAthleteRecord(
            AthleteId: Guid.NewGuid(),
            FullName: "Mariam Youssef",
            DateOfBirth: new DateOnly(2014, 8, 20),
            JerseyNumber: "7",
            AttendanceStatus: "Present",
            NationalId: "31408201234567",
            MedicalNotes: "Peanut allergy",
            GuardianName: "Youssef Ibrahim",
            GuardianPhone: "+201012345678"
        );

        var foreignDirector = CreatePersonaUser(
            AcademyRoleTemplateCatalog.AcademyDirector,
            userTenantId
        );

        var view = YouthSafeguardingPolicy.SanitizeForUser(
            athlete,
            foreignDirector,
            targetTenantId
        );

        view.FullName.Should().Be("[REDACTED OUT OF SCOPE]");
        view.NationalId.Should().BeNull();
        view.MedicalNotes.Should().BeNull();
        view.GuardianPhone.Should().BeNull();
        view.GuardianName.Should().BeNull();
    }

    [Fact]
    public async Task YouthSafeguardingPolicy_SystemProtectedUser_RequiresAuditedOverride()
    {
        var tenantId = Guid.NewGuid();
        var athlete = new YouthAthleteRecord(
            AthleteId: Guid.NewGuid(),
            FullName: "Mariam Youssef",
            DateOfBirth: new DateOnly(2014, 8, 20),
            JerseyNumber: "7",
            AttendanceStatus: "Present",
            NationalId: "31408201234567",
            MedicalNotes: "Peanut allergy",
            GuardianName: "Youssef Ibrahim",
            GuardianPhone: "+201012345678"
        );

        var platformUser = Substitute.For<ICurrentUser>();
        platformUser.TenantId.Returns(tenantId);
        platformUser.CanAccessTenant(tenantId).Returns(true);
        platformUser.IsSystemProtectedUser.Returns(true);
        platformUser.HasPermission(Arg.Any<string>()).Returns(false);
        platformUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        // Without audited platform override, standard minimization applies
        var routineView = YouthSafeguardingPolicy.SanitizeForUser(
            athlete,
            platformUser,
            tenantId,
            hasAuditedPlatformOverride: false
        );
        routineView
            .NationalId.Should()
            .BeNull("Platform operationalUser without audited override does not receive minor National ID");

        // Synchronous path without audit service fails closed even when override flag is set
        var syncOverrideAttempt = YouthSafeguardingPolicy.SanitizeForUser(
            athlete,
            platformUser,
            tenantId,
            hasAuditedPlatformOverride: true
        );
        syncOverrideAttempt
            .NationalId.Should()
            .BeNull("Platform override without immutable audit log must fail closed");

        // Async pathway with durable audit log succeeds
        var auditService = Substitute.For<IAuditService>();
        var auditedView = await YouthSafeguardingPolicy.SanitizeForUserAsync(
            athlete,
            platformUser,
            tenantId,
            auditService,
            hasAuditedPlatformOverride: true
        );

        auditedView.NationalId.Should().Be("31408201234567");
        await auditService
            .Received(1)
            .LogSecurityEventAsync(
                "ACADEMY_SAFEGUARDING_PLATFORM_OVERRIDE",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public void YouthSafeguardingPolicy_NullRestrictedFieldsOrNullUserDict_DoesNotThrow()
    {
        var athlete = new YouthAthleteRecord(
            AthleteId: Guid.NewGuid(),
            FullName: "Test Minor",
            DateOfBirth: new DateOnly(2014, 1, 1),
            JerseyNumber: "10",
            AttendanceStatus: "Present",
            NationalId: "1234567890",
            MedicalNotes: "Asthma",
            GuardianName: "Test Guardian",
            GuardianPhone: "+966500000000"
        );

        var sanitized = YouthSafeguardingPolicy.SanitizeForRestrictedFields(athlete, null);
        sanitized.FullName.Should().Be("Test Minor");
        sanitized.NationalId.Should().Be("1234567890");

        var mockUser = Substitute.For<ICurrentUser>();
        mockUser.RestrictedFields.Returns((IReadOnlyDictionary<string, List<string>>)null!);
        mockUser.IsSystemProtectedUser.Returns(false);
        mockUser.CanAccessTenant(Arg.Any<Guid>()).Returns(true);
        mockUser.HasPermission(Arg.Any<string>()).Returns(false);

        var sanitizedUserView = YouthSafeguardingPolicy.SanitizeForUser(
            athlete,
            mockUser,
            Guid.NewGuid()
        );
        sanitizedUserView.NationalId.Should().BeNull();
        sanitizedUserView.MedicalNotes.Should().BeNull();
        sanitizedUserView.GuardianPhone.Should().BeNull();
    }
}
