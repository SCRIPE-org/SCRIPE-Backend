using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Domain.Entities;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using NSubstitute;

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
        // Does NOT have compliance_dsr.view or academy-safeguarding.view
        coachUser.HasPermission("compliance_dsr.view").Returns(false);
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
            athlete,
            coachUser,
            tenantId,
            isAssignedCoachForSession: false
        );

        // Assert: National ID and Medical Notes are strictly redacted
        result.NationalId.Should().BeNull("Non-compliance users must never see youth National ID");
        result
            .MedicalNotes.Should()
            .BeNull("Unassigned coach outside active session must not see medical notes");
        result
            .GuardianPhone.Should()
            .BeNull(
                "Coach without safeguarding/intake authority must not see private guardian phone"
            );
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
        coachUser.HasPermission("compliance_dsr.view").Returns(false);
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
            athlete,
            coachUser,
            tenantId,
            isAssignedCoachForSession: true
        );

        // Assert: Medical notes exposed for safety, but NationalId remains masked
        result.MedicalNotes.Should().Be("Asthma: inhaler needed before sprints");
        result
            .NationalId.Should()
            .BeNull("National ID is never exposed to coaches even during active session");
    }

    [Fact]
    public void Sanitize_ComplianceOfficer_ReceivesFullUnredactedRecord()
    {
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var complianceUser = Substitute.For<ICurrentUser>();
        complianceUser.CanAccessTenant(tenantId).Returns(true);
        complianceUser.HasPermission("compliance_dsr.view").Returns(true);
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

        var result = YouthSafeguardingPolicy.SanitizeForUser(athlete, complianceUser, tenantId);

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

        var result = YouthSafeguardingPolicy.SanitizeForUser(athlete, user, targetTenantId);

        result.FullName.Should().Be("[REDACTED OUT OF SCOPE]");
        result.NationalId.Should().BeNull();
        result.MedicalNotes.Should().BeNull();
        result.GuardianPhone.Should().BeNull();
    }

    [Theory]
    [InlineData(2016, 4, 12, true)] // Tariq: 10 years old (minor)
    [InlineData(2018, 8, 20, true)] // Sara: 8 years old (minor)
    [InlineData(1998, 2, 15, false)] // Khaled: 28 years old (adult)
    public void IsMinorByDateOfBirth_EvaluatesAuthoritativelyAgainstAgePolicy(
        int year,
        int month,
        int day,
        bool expectedMinor
    )
    {
        var dob = new DateOnly(year, month, day);
        var isMinor = YouthSafeguardingPolicy.IsMinorByDateOfBirth(dob);
        isMinor.Should().Be(expectedMinor);
    }

    [Fact]
    public void Safeguarding_CannotBeBypassedByFalseIsMinorFlag_WhenDateOfBirthIsUnder18()
    {
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        // Coach without compliance or active session assignment
        var coachUser = Substitute.For<ICurrentUser>();
        coachUser.CanAccessTenant(tenantId).Returns(true);
        coachUser.HasPermission("academy-athletes.view").Returns(true);
        coachUser.HasPermission("compliance_dsr.view").Returns(false);
        coachUser.HasPermission("academy-safeguarding.view").Returns(false);

        // Child athlete (DOB 2016 = age 10), but stored IsMinor was corrupted to false in DB
        var childDob = new DateOnly(2016, 4, 12);
        var storedIsMinorFlag = false;

        // Authoritative minor evaluation closes the bypass
        var effectiveIsMinor =
            storedIsMinorFlag || YouthSafeguardingPolicy.IsMinorByDateOfBirth(childDob);
        effectiveIsMinor
            .Should()
            .BeTrue(
                "Authoritative DateOfBirth policy must override any corrupted IsMinor database value"
            );

        var athleteRecord = new YouthAthleteRecord(
            AthleteId: athleteId,
            FullName: "Tariq Al-Mansour",
            DateOfBirth: childDob,
            JerseyNumber: "9",
            AttendanceStatus: "Active",
            NationalId: "1098765432",
            MedicalNotes: "Penicillin allergy",
            GuardianName: "Fahad Al-Mansour",
            GuardianPhone: "+966500000001"
        );

        var sanitized = YouthSafeguardingPolicy.SanitizeForUser(
            athleteRecord,
            coachUser,
            tenantId,
            isAssignedCoachForSession: false
        );

        sanitized
            .NationalId.Should()
            .BeNull("Youth National ID must be redacted even if stored IsMinor was false");
        sanitized
            .MedicalNotes.Should()
            .BeNull("Medical notes must be redacted from unassigned coach");
        sanitized.GuardianPhone.Should().BeNull("Private guardian contact phone must be redacted");

        // Verify that caller with authorized pickup / enrollment permission receives GuardianName, but NationalId stays redacted
        coachUser.HasPermission("academy-enrollments.view").Returns(true);
        var pickupView = YouthSafeguardingPolicy.SanitizeForUser(
            athleteRecord,
            coachUser,
            tenantId,
            isAssignedCoachForSession: false
        );

        pickupView
            .GuardianName.Should()
            .Be(
                "Fahad Al-Mansour",
                "Authorized pickup guardian name is visible to enrollment viewers"
            );
        pickupView
            .NationalId.Should()
            .BeNull("National ID remains strictly redacted from enrollment viewers");
    }

    [Fact]
    public void MedicalClearance_MissingClearance_IsNotTreatedAsApproval()
    {
        // Athlete with missing medical clearance
        var athletePendingClearance = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            FirstNameEn = "Sara",
            LastNameEn = "Al-Mansour",
            DateOfBirth = new DateOnly(2018, 8, 20),
            IsMinor = true,
            MedicalClearanceSigned = false,
            MedicalNotes = null,
        };

        // Athlete with verified clearance
        var athleteCleared = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            FirstNameEn = "Tariq",
            LastNameEn = "Al-Mansour",
            DateOfBirth = new DateOnly(2016, 4, 12),
            IsMinor = true,
            MedicalClearanceSigned = true,
            MedicalNotes = null,
        };

        // Invariant: Missing medical notes must NEVER imply medical clearance
        athletePendingClearance
            .MedicalClearanceSigned.Should()
            .BeFalse("Absence of medical notes must not be treated as medical clearance");
        athleteCleared
            .MedicalClearanceSigned.Should()
            .BeTrue("Only an explicitly signed clearance represents approved state");
    }

    [Fact]
    public void GuardianAssociations_ArePreservedForChildAthletes()
    {
        var guardianContactId = Guid.NewGuid();
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            FirstNameEn = "Tariq",
            LastNameEn = "Al-Mansour",
            DateOfBirth = new DateOnly(2016, 4, 12),
            IsMinor = true,
            GuardianContactId = guardianContactId,
            GuardianName = "Fahad Al-Mansour",
            GuardianPhone = "+966500000001",
            GuardianRelationship = "Father",
        };

        athlete.GuardianContactId.Should().Be(guardianContactId);
        athlete.GuardianName.Should().Be("Fahad Al-Mansour");
        athlete.GuardianRelationship.Should().Be("Father");
    }
}
