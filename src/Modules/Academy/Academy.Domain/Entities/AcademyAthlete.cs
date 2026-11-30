using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Operational athlete record in the Academy module.
/// Links to PartyKernel for identity/relationships and SportsCore for sporting profile.
/// Enforces field-level youth safeguarding policies.
/// </summary>
public sealed class AcademyAthlete : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Person Party record in PartyKernel.
    /// </summary>
    public Guid PartyId { get; set; }

    /// <summary>
    /// Athlete sporting profile in SportsCore.
    /// </summary>
    public Guid AthleteProfileId { get; set; }

    /// <summary>
    /// Optional guardian Party in PartyKernel (null for self-paying adult athletes).
    /// </summary>
    public Guid? GuardianPartyId { get; set; }

    /// <summary>
    /// Optional primary operational branch (OrganizationCore).
    /// </summary>
    public Guid? PrimaryBranchId { get; set; }

    /// <summary>
    /// Permanent, tenant-scoped human-readable Academy Athlete Number (e.g. ATH-00001).
    /// Immutable once assigned during registration.
    /// </summary>
    public string MembershipNumber { get; set; } = string.Empty;

    /// <summary>
    /// Verified contact phone number for adult athletes.
    /// Minors use GuardianPhone; this field is null for minors.
    /// </summary>
    [AuditRedacted]
    public string? PhoneNumber { get; set; }

    /// <summary>
    /// Opaque, non-PII token used for public card verification and QR code generation.
    /// </summary>
    [AuditRedacted]
    public string? QrCodeToken { get; set; }

    public string FirstNameEn { get; set; } = string.Empty;
    public string LastNameEn { get; set; } = string.Empty;
    public string FirstNameAr { get; set; } = string.Empty;
    public string LastNameAr { get; set; } = string.Empty;

    public DateOnly DateOfBirth { get; set; }
    public string Gender { get; set; } = "Mixed";
    public bool IsMinor { get; set; }

    [AuditRedacted]
    public string? NationalId { get; set; }

    // Guardian & Emergency details
    [AuditRedacted]
    public string? GuardianName { get; set; }

    [AuditRedacted]
    public string? GuardianPhone { get; set; }
    public string? GuardianRelationship { get; set; }

    [AuditRedacted]
    public string? EmergencyContactName { get; set; }

    [AuditRedacted]
    public string? EmergencyContactPhone { get; set; }

    // Safeguarding & Medical
    public bool MedicalClearanceSigned { get; set; }

    [AuditRedacted]
    public string? MedicalNotes { get; set; }
    public bool GuardianConsentSigned { get; set; }

    public DateOnly IntakeDate { get; set; }
    public string Status { get; set; } = "Active";
}
