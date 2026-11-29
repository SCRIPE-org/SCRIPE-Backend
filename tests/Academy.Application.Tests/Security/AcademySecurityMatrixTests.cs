using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Security;
using Academy.Infrastructure.Providers;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using NSubstitute;

namespace Academy.Application.Tests.Security;

public class AcademySecurityMatrixTests
{
    private readonly AcademyPermissionProvider _permissionProvider = new();

    private ICurrentUser CreatePersonaUser(string roleCode, Guid tenantId, Guid? homeBranchId = null)
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        user.CanAccessTenant(tenantId).Returns(true);
        user.CanAccessTenant(Arg.Is<Guid>(g => g != tenantId)).Returns(false);
        user.IsSystemProtectedAdmin.Returns(false);
        user.Roles.Returns(new List<string> { roleCode });
        user.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        if (AcademyRoleTemplateCatalog.RolePermissions.TryGetValue(roleCode, out var permissions))
        {
            user.HasPermission(Arg.Any<string>()).Returns(callInfo =>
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
    public void Persona_AcademyAdmin_HasIntakeAndEnrollment_DeniedProgramDeletionAndTrialReview()
    {
        var tenantId = Guid.NewGuid();
        var admin = CreatePersonaUser(AcademyRoleTemplateCatalog.AcademyAdmin, tenantId);

        // Positive grants
        admin.HasPermission("academy-overview.view").Should().BeTrue();
        admin.HasPermission("academy-programs.create").Should().BeTrue();
        admin.HasPermission("academy-programs.update").Should().BeTrue();
        admin.HasPermission("academy-enrollments.create").Should().BeTrue();
        admin.HasPermission("academy-enrollments.update").Should().BeTrue();
        admin.HasPermission("academy-enrollments.transfer").Should().BeTrue();

        // Negative security denials: Technical trial review is reserved for coaches/technical director
        admin.HasPermission("academy-trials.review").Should().BeFalse();
        admin.HasPermission("academy-programs.delete").Should().BeFalse();
        admin.HasPermission("academy-locations.delete").Should().BeFalse();
        admin.HasPermission("academy-safeguarding.view").Should().BeFalse();
    }

    [Fact]
    public void Persona_AcademyDirector_HasFullOperationalAuthority_DeniedPlatformAdministration()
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

        // Negative security denials: Cannot perform platform administration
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
        specialist.HasPermission("academy-attendance.view").Should().BeTrue();
        specialist.HasPermission("academy-assessments.record").Should().BeTrue();

        // Negative security denials
        specialist.HasPermission("academy-programs.create").Should().BeFalse();
        specialist.HasPermission("academy-enrollments.create").Should().BeFalse();
        specialist.HasPermission("academy-trials.review").Should().BeFalse();
        specialist.HasPermission("academy-safeguarding.view").Should().BeFalse();
    }

    [Fact]
    public void Persona_TenantAdmin_HasCompleteAcademyDelegation_DeniedCrossTenantAccess()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var admin = CreatePersonaUser(AcademyRoleTemplateCatalog.TenantAdmin, tenantId);

        // Within own tenant: has operational management permissions
        admin.HasPermission("academy-overview.view").Should().BeTrue();
        admin.HasPermission("academy-programs.create").Should().BeTrue();
        admin.HasPermission("academy-safeguarding.view").Should().BeTrue();

        // Cross-tenant access is strictly denied
        MultiBranchScopeEvaluator.CanAccessBranch(admin, foreignTenantId, Guid.NewGuid())
            .Should().BeFalse("Tenant Admin cannot access a foreign tenant's branch");
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 2. MultiBranchScopeEvaluator Verification
    // ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void MultiBranchScopeEvaluator_AllowsOnlyHomeOrGrantedBranches()
    {
        var tenantId = Guid.NewGuid();
        var homeBranchId = Guid.NewGuid();
        var grantedBranchId = Guid.NewGuid();
        var unassignedBranchId = Guid.NewGuid();
        var explicitGrants = new[] { grantedBranchId };

        var coach = CreatePersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId);

        // Home branch: allowed when user has operational branch permissions (Coach has academy-sessions.view)
        MultiBranchScopeEvaluator.CanAccessBranch(coach, tenantId, homeBranchId, homeBranchId, explicitGrants)
            .Should().BeTrue("Coach can access their canonical home employment branch in HRMS");

        // Explicitly granted branch: allowed
        MultiBranchScopeEvaluator.CanAccessBranch(coach, tenantId, grantedBranchId, homeBranchId, explicitGrants)
            .Should().BeTrue("Coach can access explicitly granted operational branch");

        // Unassigned branch: rejected fail-closed
        MultiBranchScopeEvaluator.CanAccessBranch(coach, tenantId, unassignedBranchId, homeBranchId, explicitGrants)
            .Should().BeFalse("Coach cannot access branches without explicit grant or matching home branch");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_StaffHomeBranchWithoutAcademyPermissions_IsDenied()
    {
        var tenantId = Guid.NewGuid();
        var homeBranchId = Guid.NewGuid();

        // User without operational branch permissions (e.g. standard finance operator)
        var finance = CreatePersonaUser(AcademyRoleTemplateCatalog.FinanceOperator, tenantId);

        MultiBranchScopeEvaluator.CanAccessBranch(finance, tenantId, homeBranchId, homeBranchId, null)
            .Should().BeFalse("Home employment branch alone does NOT grant operational delivery branch access without permissions");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_CrossTenantAccess_StrictlyRejectedFailClosed()
    {
        var userTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        var director = CreatePersonaUser(AcademyRoleTemplateCatalog.AcademyDirector, userTenantId);

        MultiBranchScopeEvaluator.CanAccessBranch(director, targetTenantId, branchId, branchId, new[] { branchId })
            .Should().BeFalse("Cross-tenant access must be rejected fail-closed regardless of branch ID matching");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_CoachAccessingUnassignedGroup_IsRejectedFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var assignedGroupId = Guid.NewGuid();
        var unassignedGroupId = Guid.NewGuid();

        var coach = CreatePersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId);

        // Assigned group -> allowed
        MultiBranchScopeEvaluator.CanCoachAccessGroup(coach, tenantId, assignedGroupId, new[] { assignedGroupId })
            .Should().BeTrue("Coach can access assigned training group");

        // Unassigned group -> denied fail-closed
        MultiBranchScopeEvaluator.CanCoachAccessGroup(coach, tenantId, unassignedGroupId, new[] { assignedGroupId })
            .Should().BeFalse("Coach cannot access unassigned training group");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_SupervisorBypassesGroupAssignmentViaPBAC()
    {
        var tenantId = Guid.NewGuid();
        var unassignedGroupId = Guid.NewGuid();

        var headCoach = CreatePersonaUser(AcademyRoleTemplateCatalog.HeadCoach, tenantId);

        // Head Coach holds academy-trials.review -> recognized as supervisor server-side
        MultiBranchScopeEvaluator.CanCoachAccessGroup(headCoach, tenantId, unassignedGroupId, null)
            .Should().BeTrue("Head Coach / Supervisor bypasses group assignment via server-side PBAC");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_CoachAccessingUnassignedAthlete_IsRejectedFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var enrolledAthleteId = Guid.NewGuid();
        var otherGroupAthleteId = Guid.NewGuid();

        var coach = CreatePersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId);

        // Athlete in coach's group roster -> allowed
        MultiBranchScopeEvaluator.CanCoachAccessAthlete(coach, tenantId, enrolledAthleteId, new[] { enrolledAthleteId })
            .Should().BeTrue("Coach can access athlete in assigned roster");

        // Athlete in different group -> denied fail-closed
        MultiBranchScopeEvaluator.CanCoachAccessAthlete(coach, tenantId, otherGroupAthleteId, new[] { enrolledAthleteId })
            .Should().BeFalse("Coach cannot access athlete from unassigned group");
    }

    [Fact]
    public void MultiBranchScopeEvaluator_EmptyGuidIdentifiers_StrictlyFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var coach = CreatePersonaUser(AcademyRoleTemplateCatalog.Coach, tenantId);

        // Empty branch
        MultiBranchScopeEvaluator.CanAccessBranch(coach, tenantId, Guid.Empty, branchId)
            .Should().BeFalse("Empty target branch must fail closed");

        // Empty tenant
        MultiBranchScopeEvaluator.CanAccessBranch(coach, Guid.Empty, branchId, branchId)
            .Should().BeFalse("Empty target tenant must fail closed");

        // Empty group
        MultiBranchScopeEvaluator.CanCoachAccessGroup(coach, tenantId, Guid.Empty, new[] { Guid.Empty })
            .Should().BeFalse("Empty target group must fail closed");

        // Empty athlete
        MultiBranchScopeEvaluator.CanCoachAccessAthlete(coach, tenantId, Guid.Empty, new[] { Guid.Empty })
            .Should().BeFalse("Empty target athlete must fail closed");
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
            athlete, coach, tenantId, isAssignedCoachForSession: false, hasEmergencyCarePurpose: false);

        sanitizedView.FullName.Should().Be("Ziad Ahmed");
        sanitizedView.JerseyNumber.Should().Be("10");

        // NationalId, MedicalNotes, and GuardianPhone MUST be stripped
        sanitizedView.NationalId.Should().BeNull("National ID must be withheld from basic coaching view");
        sanitizedView.MedicalNotes.Should().BeNull("Medical notes require active session or safeguarding grant");
        sanitizedView.GuardianPhone.Should().BeNull("Guardian phone requires emergency care or intake grant");
        sanitizedView.GuardianName.Should().Be("Ahmed Hassan", "Guardian name is visible for pickup verification");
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
            athlete, coach, tenantId, isAssignedCoachForSession: true, hasEmergencyCarePurpose: false);

        // Medical alert is available to ensure child safety on the pitch
        sessionView.MedicalNotes.Should().Be("Asthma - Inhaler in coach bag", "Coach must see medical alerts during active delivery");

        // NationalId and private phone remain withheld
        sessionView.NationalId.Should().BeNull("Coach never receives National ID during routine delivery");
        sessionView.GuardianPhone.Should().BeNull("Routine session does not expose private phone without emergency flag");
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
            athlete, coach, tenantId, isAssignedCoachForSession: true, hasEmergencyCarePurpose: true);

        emergencyView.MedicalNotes.Should().Be("Asthma - Inhaler in coach bag");
        emergencyView.GuardianPhone.Should().Be("+966501234567", "Emergency incident grants phone access to assigned coach");
        emergencyView.NationalId.Should().BeNull("Even in emergency, National ID remains withheld");
    }

    [Fact]
    public void YouthSafeguardingPolicy_AcademyDirectorAndAdmin_DoNotReceiveNationalIdByDefault()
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
        var admin = CreatePersonaUser(AcademyRoleTemplateCatalog.AcademyAdmin, tenantId);

        var directorView = YouthSafeguardingPolicy.SanitizeForUser(athlete, director, tenantId);
        var adminView = YouthSafeguardingPolicy.SanitizeForUser(athlete, admin, tenantId);

        // Neither Director nor Admin receives government National ID without explicit compliance/PII grant
        directorView.NationalId.Should().BeNull("National ID is withheld from Director by default");
        adminView.NationalId.Should().BeNull("National ID is withheld from Admin by default");

        // Director has academy-safeguarding.view -> receives medical and guardian phone
        directorView.MedicalNotes.Should().Be("Peanut allergy");
        directorView.GuardianPhone.Should().Be("+201012345678");

        // Admin has academy-enrollments.manage -> receives guardian phone for intake
        adminView.GuardianPhone.Should().Be("+201012345678");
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
        complianceUser.HasPermission("compliance.dsr.view").Returns(true);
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

        var foreignDirector = CreatePersonaUser(AcademyRoleTemplateCatalog.AcademyDirector, userTenantId);

        var view = YouthSafeguardingPolicy.SanitizeForUser(athlete, foreignDirector, targetTenantId);

        view.FullName.Should().Be("[REDACTED OUT OF SCOPE]");
        view.NationalId.Should().BeNull();
        view.MedicalNotes.Should().BeNull();
        view.GuardianPhone.Should().BeNull();
        view.GuardianName.Should().BeNull();
    }

    [Fact]
    public void YouthSafeguardingPolicy_SystemProtectedAdmin_RequiresAuditedOverride()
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

        var platformAdmin = Substitute.For<ICurrentUser>();
        platformAdmin.TenantId.Returns(tenantId);
        platformAdmin.CanAccessTenant(tenantId).Returns(true);
        platformAdmin.IsSystemProtectedAdmin.Returns(true);
        platformAdmin.HasPermission(Arg.Any<string>()).Returns(false);
        platformAdmin.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        // Without audited platform override, standard minimization applies
        var routineView = YouthSafeguardingPolicy.SanitizeForUser(
            athlete, platformAdmin, tenantId, hasAuditedPlatformOverride: false);

        routineView.NationalId.Should().BeNull("Platform admin without audited override does not receive minor National ID");

        // With explicit audited platform override contract
        var auditedView = YouthSafeguardingPolicy.SanitizeForUser(
            athlete, platformAdmin, tenantId, hasAuditedPlatformOverride: true);

        auditedView.NationalId.Should().Be("31408201234567");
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
        mockUser.IsSystemProtectedAdmin.Returns(false);
        mockUser.CanAccessTenant(Arg.Any<Guid>()).Returns(true);
        mockUser.HasPermission(Arg.Any<string>()).Returns(false);

        var sanitizedUserView = YouthSafeguardingPolicy.SanitizeForUser(athlete, mockUser, Guid.NewGuid());
        sanitizedUserView.NationalId.Should().BeNull();
        sanitizedUserView.MedicalNotes.Should().BeNull();
        sanitizedUserView.GuardianPhone.Should().BeNull();
    }
}
