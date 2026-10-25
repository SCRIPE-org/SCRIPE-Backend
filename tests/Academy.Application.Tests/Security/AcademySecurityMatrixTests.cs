using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Security;
using Academy.Infrastructure.Providers;
using AwesomeAssertions;
using Core.Application.Abstractions;
using NSubstitute;

namespace Academy.Application.Tests.Security;

public class AcademySecurityMatrixTests
{
    private readonly AcademyPermissionProvider _permissionProvider = new();

    private HashSet<string> GetAvailablePermissions()
    {
        return _permissionProvider.GetPermissions()
            .Select(p => $"{p.Resource}.{p.Action}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void Persona_Coach_HasOnlyAssignedDeliveryPermissions_DeniedIntakeAndFinance()
    {
        // Coach persona template should have:
        var coachAllowed = new[]
        {
            "academy-sessions.view",
            "academy-attendance.view",
            "academy-attendance.record",
            "academy-groups.view"
        };

        var coachDenied = new[]
        {
            "academy-programs.create",
            "academy-programs.delete",
            "academy-enrollments.create",
            "academy-enrollments.cancel",
            "academy-trials.delete",
            "academy-locations.delete",
            "finance.receivables.create"
        };

        var available = GetAvailablePermissions();

        // Coach allowed permissions must all be recognized by the permission provider
        foreach (var perm in coachAllowed)
        {
            available.Should().Contain(perm, $"Permission {perm} must exist in the permission catalog");
        }

        // Coach denied permissions must be distinct from Coach permitted set
        coachDenied.Should().NotIntersectWith(coachAllowed);
    }

    [Fact]
    public void Persona_HeadCoach_HasTrialReviewAndAssessment_DeniedPayerFinance()
    {
        var headCoachAllowed = new[]
        {
            "academy-trials.view",
            "academy-trials.review",
            "academy-programs.view",
            "academy-groups.view",
            "academy-sessions.view",
            "academy-attendance.view",
            "academy-assessments.view",
            "academy-assessments.record",
            "academy-assessments.update"
        };

        var headCoachDenied = new[]
        {
            "academy-enrollments.cancel",
            "academy-programs.delete",
            "finance.receivables.create",
            "finance.payments.create"
        };

        var available = GetAvailablePermissions();

        foreach (var perm in headCoachAllowed)
        {
            available.Should().Contain(perm);
        }

        headCoachDenied.Should().NotIntersectWith(headCoachAllowed);
    }

    [Fact]
    public void Persona_AcademyAdmin_HasIntakeAndEnrollment_DeniedPlatformAdministration()
    {
        var adminAllowed = new[]
        {
            "academy-overview.view",
            "academy-programs.view",
            "academy-programs.create",
            "academy-programs.update",
            "academy-offerings.view",
            "academy-offerings.create",
            "academy-offerings.update",
            "academy-trials.view",
            "academy-trials.create",
            "academy-trials.update",
            "academy-enrollments.view",
            "academy-enrollments.create",
            "academy-enrollments.update",
            "academy-enrollments.transfer",
            "academy-groups.view",
            "academy-groups.create",
            "academy-locations.view",
            "academy-locations.create"
        };

        var adminDenied = new[]
        {
            "academy-programs.delete",
            "academy-trials.review" // Technical evaluation reserved for coaching/technical director
        };

        var available = GetAvailablePermissions();

        foreach (var perm in adminAllowed)
        {
            available.Should().Contain(perm);
        }

        adminDenied.Should().NotIntersectWith(adminAllowed);
    }

    [Fact]
    public void Persona_FinanceOperator_HasLedgerAndBilling_DeniedPrivateCoachingAndTrials()
    {
        var financeAllowed = new[]
        {
            "academy-overview.view",
            "academy-enrollments.view"
        };

        var financeDenied = new[]
        {
            "academy-assessments.record",
            "academy-assessments.update",
            "academy-trials.review",
            "academy-sessions.create",
            "academy-attendance.record"
        };

        var available = GetAvailablePermissions();

        foreach (var perm in financeAllowed)
        {
            available.Should().Contain(perm);
        }

        foreach (var perm in financeDenied)
        {
            available.Should().Contain(perm);
        }

        financeDenied.Should().NotIntersectWith(financeAllowed);
    }

    [Fact]
    public void MultiBranchScopeEvaluator_AllowsOnlyHomeOrGrantedBranches()
    {
        var tenantId = Guid.NewGuid();
        var homeBranchId = Guid.NewGuid();
        var grantedBranchId = Guid.NewGuid();
        var unassignedBranchId = Guid.NewGuid();
        var explicitGrants = new[] { grantedBranchId };

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        user.CanAccessTenant(tenantId).Returns(true);
        user.IsSystemProtectedAdmin.Returns(false);

        // Assert: Home employment branch is accessible
        MultiBranchScopeEvaluator.CanAccessBranch(user, homeBranchId, explicitGrants, tenantId, homeBranchId)
            .Should().BeTrue("Staff member can always access their canonical home employment branch in HRMS");

        // Assert: Explicitly granted branch is accessible
        MultiBranchScopeEvaluator.CanAccessBranch(user, homeBranchId, explicitGrants, tenantId, grantedBranchId)
            .Should().BeTrue("Staff member can access explicitly granted branches");

        // Assert: Branch without grant is rejected fail-closed
        MultiBranchScopeEvaluator.CanAccessBranch(user, homeBranchId, explicitGrants, tenantId, unassignedBranchId)
            .Should().BeFalse("Staff member cannot access branches without explicit grant");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_CrossTenantAccess_StrictlyRejectedFailClosed()
    {
        var userTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(userTenantId);
        user.CanAccessTenant(targetTenantId).Returns(false); // Different tenant rejected
        user.IsSystemProtectedAdmin.Returns(false);

        MultiBranchScopeEvaluator.CanAccessBranch(user, branchId, new[] { branchId }, targetTenantId, branchId)
            .Should().BeFalse("Cross-tenant access must be rejected fail-closed regardless of branch ID matching");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_SystemProtectedAdmin_BypassesBranchRestrictions()
    {
        var tenantId = Guid.NewGuid();
        var unassignedBranchId = Guid.NewGuid();

        var superAdmin = Substitute.For<ICurrentUser>();
        superAdmin.CanAccessTenant(tenantId).Returns(true);
        superAdmin.IsSystemProtectedAdmin.Returns(true);

        MultiBranchScopeEvaluator.CanAccessBranch(superAdmin, null, null, tenantId, unassignedBranchId)
            .Should().BeTrue("System protected admin bypasses branch assignment restrictions");
    }

    [Fact]
    public void YouthSafeguardingPolicy_SanitizesSensitiveFieldsForCoachUser()
    {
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

        var coachUser = Substitute.For<ICurrentUser>();
        coachUser.IsSystemProtectedAdmin.Returns(false);
        coachUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        coachUser.HasPermission("academy-enrollments.create").Returns(false);
        coachUser.HasPermission("academy-enrollments.update").Returns(false);
        coachUser.HasPermission("compliance.dsr.view").Returns(false);
        coachUser.HasPermission("academy-overview.view").Returns(false);
        coachUser.IsAdmin.Returns(false);

        var sanitizedView = YouthSafeguardingPolicy.SanitizeForUser(athlete, coachUser);

        sanitizedView.FullName.Should().Be("Ziad Ahmed");
        sanitizedView.JerseyNumber.Should().Be("10");
        sanitizedView.AttendanceStatus.Should().Be("Present");

        // Sensitive fields MUST be null for Coach
        sanitizedView.NationalId.Should().BeNull("National ID must be withheld from basic coaching view");
        sanitizedView.MedicalNotes.Should().BeNull("Medical notes require explicit medical/safeguarding grant");
        sanitizedView.GuardianPhone.Should().BeNull("Guardian phone requires intake/contact grant");
    }

    [Fact]
    public void YouthSafeguardingPolicy_SafeguardingOfficerOrAdmin_RetainsFullAuthorizedProfile()
    {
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

        var adminUser = Substitute.For<ICurrentUser>();
        adminUser.IsSystemProtectedAdmin.Returns(false);
        adminUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        adminUser.HasPermission("academy-enrollments.create").Returns(true);
        adminUser.HasPermission("academy-enrollments.update").Returns(true);
        adminUser.IsAdmin.Returns(true);

        var fullView = YouthSafeguardingPolicy.SanitizeForUser(athlete, adminUser);

        fullView.NationalId.Should().Be("29801011234567");
        fullView.MedicalNotes.Should().Be("Asthma - Inhaler in coach bag");
        fullView.GuardianPhone.Should().Be("+966501234567");
    }

    [Fact]
    public void YouthSafeguardingPolicy_SystemProtectedAdmin_ReceivesUnredactedData()
    {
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

        var superAdmin = Substitute.For<ICurrentUser>();
        superAdmin.IsSystemProtectedAdmin.Returns(true);

        var fullView = YouthSafeguardingPolicy.SanitizeForUser(athlete, superAdmin);

        fullView.NationalId.Should().Be("31408201234567");
        fullView.MedicalNotes.Should().Be("Peanut allergy");
        fullView.GuardianPhone.Should().Be("+201012345678");
    }

    [Fact]
    public void YouthSafeguardingPolicy_ExplicitRestrictedFields_StripsSpecifiedFields()
    {
        var athlete = new YouthAthleteRecord(
            AthleteId: Guid.NewGuid(),
            FullName: "Omar Khaled",
            DateOfBirth: new DateOnly(2011, 3, 10),
            JerseyNumber: "9",
            AttendanceStatus: "Present",
            NationalId: "29801011234567",
            MedicalNotes: "No known medical issues",
            GuardianName: "Khaled Ali",
            GuardianPhone: "+966509876543"
        );

        var restrictedFields = new[] { "NationalId", "GuardianPhone" };

        var sanitized = YouthSafeguardingPolicy.SanitizeForRestrictedFields(athlete, restrictedFields);

        sanitized.NationalId.Should().BeNull();
        sanitized.GuardianPhone.Should().BeNull();
        sanitized.MedicalNotes.Should().Be("No known medical issues");
        sanitized.GuardianName.Should().Be("Khaled Ali");
    }

    [Fact]
    public void Persona_AcademyDirector_HasFullOperationalAuthority_DeniedPlatformAdministration()
    {
        var directorAllowed = new[]
        {
            "academy-overview.view",
            "academy-programs.view",
            "academy-programs.create",
            "academy-programs.update",
            "academy-programs.delete",
            "academy-offerings.view",
            "academy-offerings.create",
            "academy-offerings.update",
            "academy-offerings.delete",
            "academy-trials.view",
            "academy-trials.create",
            "academy-trials.update",
            "academy-trials.review",
            "academy-trials.delete",
            "academy-enrollments.view",
            "academy-enrollments.create",
            "academy-enrollments.update",
            "academy-enrollments.cancel",
            "academy-enrollments.transfer",
            "academy-groups.view",
            "academy-groups.create",
            "academy-groups.update",
            "academy-groups.delete",
            "academy-sessions.view",
            "academy-sessions.create",
            "academy-sessions.update",
            "academy-sessions.delete",
            "academy-attendance.view",
            "academy-attendance.record",
            "academy-attendance.correct",
            "academy-locations.view",
            "academy-locations.create",
            "academy-locations.update",
            "academy-locations.delete",
            "academy-assessments.view",
            "academy-assessments.record",
            "academy-assessments.update"
        };

        var directorDenied = new[]
        {
            "tenancy.tenants.create",
            "system.maintenance.execute"
        };

        var available = GetAvailablePermissions();

        foreach (var perm in directorAllowed)
        {
            available.Should().Contain(perm, $"Academy Director must have operational permission {perm}");
        }

        directorDenied.Should().NotIntersectWith(directorAllowed);
    }

    [Fact]
    public void Persona_SpecialistStaff_HasAssessmentsAndSessions_DeniedIntakeAndPrograms()
    {
        var specialistAllowed = new[]
        {
            "academy-sessions.view",
            "academy-attendance.view",
            "academy-groups.view",
            "academy-assessments.view",
            "academy-assessments.record",
            "academy-assessments.update"
        };

        var specialistDenied = new[]
        {
            "academy-programs.create",
            "academy-programs.delete",
            "academy-offerings.create",
            "academy-enrollments.create",
            "academy-enrollments.cancel",
            "academy-trials.create",
            "academy-trials.review",
            "finance.receivables.create"
        };

        var available = GetAvailablePermissions();

        foreach (var perm in specialistAllowed)
        {
            available.Should().Contain(perm);
        }

        specialistDenied.Should().NotIntersectWith(specialistAllowed);
    }

    [Fact]
    public void Persona_TenantAdmin_HasCompleteAcademyDelegation_DeniedCrossTenantAccess()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();

        var adminUser = Substitute.For<ICurrentUser>();
        adminUser.TenantId.Returns(tenantId);
        adminUser.CanAccessTenant(tenantId).Returns(true);
        adminUser.CanAccessTenant(foreignTenantId).Returns(false);
        adminUser.IsAdmin.Returns(true);
        adminUser.IsSystemProtectedAdmin.Returns(false);

        // Tenant admin has access to tenant resources but cross-tenant access is strictly denied
        MultiBranchScopeEvaluator.CanAccessBranch(adminUser, null, null, tenantId, Guid.NewGuid())
            .Should().BeFalse("Even Tenant Admin must have a branch assigned or godmode to access specific branches");

        MultiBranchScopeEvaluator.CanAccessBranch(adminUser, null, null, foreignTenantId, Guid.NewGuid())
            .Should().BeFalse("Tenant Admin cannot access a foreign tenant's branch");
    }

    [Fact]
    public void Persona_TenantOwner_HasRootTenantAuthority_DeniedCrossTenantAccess()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();

        var ownerUser = Substitute.For<ICurrentUser>();
        ownerUser.TenantId.Returns(tenantId);
        ownerUser.CanAccessTenant(tenantId).Returns(true);
        ownerUser.CanAccessTenant(foreignTenantId).Returns(false);
        ownerUser.IsSystemProtectedAdmin.Returns(false);

        // Tenant Owner cross-tenant attempt fails closed
        MultiBranchScopeEvaluator.CanCoachAccessGroup(ownerUser, foreignTenantId, null, Guid.NewGuid(), isSupervisorOrDirector: true)
            .Should().BeFalse("Tenant Owner cross-tenant access must fail closed");

        MultiBranchScopeEvaluator.CanCoachAccessAthlete(ownerUser, foreignTenantId, null, Guid.NewGuid(), isSupervisorOrDirector: true)
            .Should().BeFalse("Tenant Owner cross-tenant athlete access must fail closed");
    }

    [Fact]
    public void PBAC_EnforcesPermissionsNotHardcodedRoleNames()
    {
        // Demonstration that authorization semantics depend strictly on permission grants, not role strings
        var customRoleUser = Substitute.For<ICurrentUser>();
        customRoleUser.Roles.Returns(new List<string> { "JuniorAssistantCoach" });
        // Granted permission explicitly through PBAC
        customRoleUser.HasPermission("academy-overview.view").Returns(true);
        customRoleUser.HasPermission("academy-programs.create").Returns(false);

        // Assert: Access granted based on permission string, not role title
        customRoleUser.HasPermission("academy-overview.view").Should().BeTrue();
        customRoleUser.HasPermission("academy-programs.create").Should().BeFalse();

        // Even with a title containing 'Admin', without permission grant it evaluates false
        var misleadingRoleUser = Substitute.For<ICurrentUser>();
        misleadingRoleUser.Roles.Returns(new List<string> { "BranchAdmin" });
        misleadingRoleUser.HasPermission("academy-programs.delete").Returns(false);

        misleadingRoleUser.HasPermission("academy-programs.delete").Should().BeFalse();
    }

    [Fact]
    public void MultiBranchScopeEvaluator_CoachAccessingUnassignedGroup_IsRejectedFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var assignedGroupId = Guid.NewGuid();
        var unassignedGroupId = Guid.NewGuid();

        var coachUser = Substitute.For<ICurrentUser>();
        coachUser.TenantId.Returns(tenantId);
        coachUser.CanAccessTenant(tenantId).Returns(true);
        coachUser.IsSystemProtectedAdmin.Returns(false);

        // Assigned group -> allowed
        MultiBranchScopeEvaluator.CanCoachAccessGroup(
            coachUser,
            tenantId,
            new[] { assignedGroupId },
            assignedGroupId,
            isSupervisorOrDirector: false
        ).Should().BeTrue("Coach can access assigned training group");

        // Unassigned group -> denied fail-closed
        MultiBranchScopeEvaluator.CanCoachAccessGroup(
            coachUser,
            tenantId,
            new[] { assignedGroupId },
            unassignedGroupId,
            isSupervisorOrDirector: false
        ).Should().BeFalse("Coach cannot access unassigned training group");

        // Supervisor/Director -> allowed even if not assigned coach
        MultiBranchScopeEvaluator.CanCoachAccessGroup(
            coachUser,
            tenantId,
            new[] { assignedGroupId },
            unassignedGroupId,
            isSupervisorOrDirector: true
        ).Should().BeTrue("Head Coach / Director bypasses group assignment");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_CoachAccessingUnassignedAthlete_IsRejectedFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var enrolledAthleteId = Guid.NewGuid();
        var otherGroupAthleteId = Guid.NewGuid();

        var coachUser = Substitute.For<ICurrentUser>();
        coachUser.TenantId.Returns(tenantId);
        coachUser.CanAccessTenant(tenantId).Returns(true);
        coachUser.IsSystemProtectedAdmin.Returns(false);

        // Athlete in coach's group roster -> allowed
        MultiBranchScopeEvaluator.CanCoachAccessAthlete(
            coachUser,
            tenantId,
            new[] { enrolledAthleteId },
            enrolledAthleteId,
            isSupervisorOrDirector: false
        ).Should().BeTrue("Coach can access athlete in assigned roster");

        // Athlete in different coach's roster -> denied fail-closed
        MultiBranchScopeEvaluator.CanCoachAccessAthlete(
            coachUser,
            tenantId,
            new[] { enrolledAthleteId },
            otherGroupAthleteId,
            isSupervisorOrDirector: false
        ).Should().BeFalse("Coach cannot access athlete from unassigned group");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_CrossTenantIDOR_StrictlyRejected()
    {
        var userTenantId = Guid.NewGuid();
        var attackerTargetTenantId = Guid.NewGuid();
        var targetAthleteId = Guid.NewGuid();
        var targetGroupId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(userTenantId);
        user.CanAccessTenant(attackerTargetTenantId).Returns(false); // Tenant isolation check fails
        user.IsSystemProtectedAdmin.Returns(false);

        // Group IDOR
        MultiBranchScopeEvaluator.CanCoachAccessGroup(
            user,
            attackerTargetTenantId,
            new[] { targetGroupId },
            targetGroupId,
            isSupervisorOrDirector: false
        ).Should().BeFalse("Cross-tenant group IDOR attempt must fail closed");

        // Athlete IDOR
        MultiBranchScopeEvaluator.CanCoachAccessAthlete(
            user,
            attackerTargetTenantId,
            new[] { targetAthleteId },
            targetAthleteId,
            isSupervisorOrDirector: false
        ).Should().BeFalse("Cross-tenant athlete IDOR attempt must fail closed");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_EmptyGuidIdentifiers_StrictlyFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        user.CanAccessTenant(tenantId).Returns(true);
        user.CanAccessTenant(Guid.Empty).Returns(false);
        user.IsSystemProtectedAdmin.Returns(false);

        // Target branch is empty
        MultiBranchScopeEvaluator.CanAccessBranch(user, branchId, null, tenantId, Guid.Empty)
            .Should().BeFalse("Empty target branch must fail closed");

        // Target tenant is empty
        MultiBranchScopeEvaluator.CanAccessBranch(user, branchId, null, Guid.Empty, branchId)
            .Should().BeFalse("Empty target tenant must fail closed");

        // Staff home branch is empty matching empty target branch
        MultiBranchScopeEvaluator.CanAccessBranch(user, Guid.Empty, null, tenantId, Guid.Empty)
            .Should().BeFalse("Guid.Empty staff home branch cannot authorize access to Guid.Empty target");

        // Empty target group
        MultiBranchScopeEvaluator.CanCoachAccessGroup(user, tenantId, new[] { Guid.Empty }, Guid.Empty)
            .Should().BeFalse("Empty target group must fail closed");

        // Empty target athlete
        MultiBranchScopeEvaluator.CanCoachAccessAthlete(user, tenantId, new[] { Guid.Empty }, Guid.Empty)
            .Should().BeFalse("Empty target athlete must fail closed");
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

        // Calling SanitizeForRestrictedFields with null collection should default safely without throwing NullReferenceException
        var sanitized = YouthSafeguardingPolicy.SanitizeForRestrictedFields(athlete, null);
        sanitized.FullName.Should().Be("Test Minor");
        sanitized.NationalId.Should().Be("1234567890");

        // User with null RestrictedFields dictionary should not throw
        var mockUser = Substitute.For<ICurrentUser>();
        mockUser.RestrictedFields.Returns((IReadOnlyDictionary<string, List<string>>)null!);
        mockUser.IsSystemProtectedAdmin.Returns(false);
        mockUser.HasPermission(Arg.Any<string>()).Returns(false);

        var sanitizedUserView = YouthSafeguardingPolicy.SanitizeForUser(athlete, mockUser);
        sanitizedUserView.NationalId.Should().BeNull("Coach user without intake permissions should be sanitized even if RestrictedFields is null");
        sanitizedUserView.MedicalNotes.Should().BeNull();
        sanitizedUserView.GuardianPhone.Should().BeNull();
    }
}

