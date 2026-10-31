using Core.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using NSubstitute;
using AwesomeAssertions;

namespace Academy.Application.Tests.Integrity;

public class YouthSafeguardingSecurityTests
{
    [Fact]
    public void Sanitize_CoachWithoutSafeguardingOrSessionAssignment_MasksNationalIdAndMedicalNotes()
    {
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var coachUser = Substitute.For<ICurrentUser>();
        coachUser.CanAccessTenant(tenantId).Returns(true);
        coachUser.HasPermission("academy-athletes.view").Returns(true);
        coachUser.HasPermission("academy-sessions.view").Returns(true);
        // Does NOT have compliance.dsr.view or academy-safeguarding.view
        coachUser.HasPermission("compliance.dsr.view").Returns(false);
        coachUser.HasPermission("academy-safeguarding.view").Returns(false);

        var athlete = new YouthAthleteRecord(
            AthleteId: athleteId,
            FullName: "Sami Al-Jabir",
            DateOfBirth: new DateOnly(2013, 4, 15),
            JerseyNumber: "10",
            AttendanceStatus: "Present",
            NationalId: "1098765432",
            MedicalNotes: "Severe peanut allergy, carries EpiPen in backpack",
            GuardianName: "Mansoor Al-Jabir",
            GuardianPhone: "+966555123456"
        );

        var result = YouthSafeguardingPolicy.SanitizeForUser(
            athlete, coachUser, tenantId, isAssignedCoachForSession: false);

        // Assert: National ID and Medical Notes are strictly redacted
        result.NationalId.Should().BeNull("Non-compliance users must never see youth National ID");
        result.MedicalNotes.Should().BeNull("Unassigned coach outside active session must not see medical notes");
        result.GuardianPhone.Should().BeNull("Coach without safeguarding/intake authority must not see private guardian phone");
        result.FullName.Should().Be("Sami Al-Jabir");
    }

    [Fact]
    public void Sanitize_AssignedDeliveryCoachDuringSession_ReceivesMedicalNotesForChildSafety()
    {
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var coachUser = Substitute.For<ICurrentUser>();
        coachUser.CanAccessTenant(tenantId).Returns(true);
        coachUser.HasPermission("academy-sessions.view").Returns(true);
        coachUser.HasPermission("academy-attendance.record").Returns(true);
        coachUser.HasPermission("compliance.dsr.view").Returns(false);
        coachUser.HasPermission("academy-safeguarding.view").Returns(false);

        var athlete = new YouthAthleteRecord(
            AthleteId: athleteId,
            FullName: "Sami Al-Jabir",
            DateOfBirth: new DateOnly(2013, 4, 15),
            JerseyNumber: "10",
            AttendanceStatus: "Present",
            NationalId: "1098765432",
            MedicalNotes: "Asthma: inhaler needed before sprints",
            GuardianName: "Mansoor Al-Jabir",
            GuardianPhone: "+966555123456"
        );

        // Assigned coach on session roster
        var result = YouthSafeguardingPolicy.SanitizeForUser(
            athlete, coachUser, tenantId, isAssignedCoachForSession: true);

        // Assert: Medical notes exposed for safety, but NationalId remains masked
        result.MedicalNotes.Should().Be("Asthma: inhaler needed before sprints");
        result.NationalId.Should().BeNull("National ID is never exposed to coaches even during active session");
    }

    [Fact]
    public void Sanitize_ComplianceOfficer_ReceivesFullUnredactedRecord()
    {
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var complianceUser = Substitute.For<ICurrentUser>();
        complianceUser.CanAccessTenant(tenantId).Returns(true);
        complianceUser.HasPermission("compliance.dsr.view").Returns(true);
        complianceUser.HasPermission("academy-safeguarding.view").Returns(true);

        var athlete = new YouthAthleteRecord(
            AthleteId: athleteId,
            FullName: "Sami Al-Jabir",
            DateOfBirth: new DateOnly(2013, 4, 15),
            JerseyNumber: "10",
            AttendanceStatus: "Present",
            NationalId: "1098765432",
            MedicalNotes: "Asthma: inhaler needed",
            GuardianName: "Mansoor Al-Jabir",
            GuardianPhone: "+966555123456"
        );

        var result = YouthSafeguardingPolicy.SanitizeForUser(
            athlete, complianceUser, tenantId);

        result.NationalId.Should().Be("1098765432");
        result.MedicalNotes.Should().Be("Asthma: inhaler needed");
        result.GuardianPhone.Should().Be("+966555123456");
    }

    [Fact]
    public void Sanitize_CrossTenantCaller_ReceivesFullyRedactedView()
    {
        var userTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.CanAccessTenant(targetTenantId).Returns(false); // Cross-tenant rejected

        var athlete = new YouthAthleteRecord(
            AthleteId: Guid.NewGuid(),
            FullName: "Sami Al-Jabir",
            DateOfBirth: new DateOnly(2013, 4, 15),
            JerseyNumber: "10",
            AttendanceStatus: "Present",
            NationalId: "1098765432",
            MedicalNotes: "Confidential",
            GuardianName: "Mansoor Al-Jabir",
            GuardianPhone: "+966555123456"
        );

        var result = YouthSafeguardingPolicy.SanitizeForUser(
            athlete, user, targetTenantId);

        result.FullName.Should().Be("[REDACTED OUT OF SCOPE]");
        result.NationalId.Should().BeNull();
        result.MedicalNotes.Should().BeNull();
        result.GuardianPhone.Should().BeNull();
    }
}
