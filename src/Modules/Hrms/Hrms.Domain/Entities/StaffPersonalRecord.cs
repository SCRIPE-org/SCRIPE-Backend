using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Confidential personnel records, Egypt-first government identifiers, family summary,
/// banking coordinates, and occupational fitness (Sprint 03).
/// </summary>
public class StaffPersonalRecord : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Foreign logical key to StaffMember (one-to-one per tenant)
    /// </summary>
    public Guid StaffMemberId { get; set; }

    // ── Personal & Demographics ──────────────────────────────
    [AuditRedacted]
    public DateTime? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Nationality { get; set; }
    public string? MaritalStatus { get; set; }
    public MilitaryStatus MilitaryStatus { get; set; } = MilitaryStatus.NotApplicable;

    // ── Government & Statutory Identifiers ───────────────────
    [AuditRedacted]
    public string? NationalId { get; set; }

    [AuditRedacted]
    public string? SocialInsuranceNumber { get; set; }

    [AuditRedacted]
    public string? TaxId { get; set; }

    // ── Emergency Contact ────────────────────────────────────
    [AuditRedacted]
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactRelationship { get; set; }

    [AuditRedacted]
    public string? EmergencyContactPhone { get; set; }

    // ── Family / Dependents Summary ──────────────────────────
    public int DependentsCount { get; set; }

    // ── Banking & Disbursement References ────────────────────
    [AuditRedacted]
    public string? BankName { get; set; }

    [AuditRedacted]
    public string? BankAccountNumber { get; set; }

    [AuditRedacted]
    public string? Iban { get; set; }

    [AuditRedacted]
    public string? SwiftCode { get; set; }

    [AuditRedacted]
    public string? BankAccountHolderName { get; set; }

    public string? BankBranchCode { get; set; }

    public PayrollPaymentChannel PaymentChannel { get; set; } = PayrollPaymentChannel.BankTransfer;

    // ── Occupational Fitness (Work readiness only, no clinical records) ─
    public MedicalFitnessStatus MedicalFitnessStatus { get; set; } =
        MedicalFitnessStatus.NotSpecified;
    public DateTime? MedicalCertificateExpiryDate { get; set; }

    [AuditRedacted]
    public string? MedicalRestrictions { get; set; }
}
