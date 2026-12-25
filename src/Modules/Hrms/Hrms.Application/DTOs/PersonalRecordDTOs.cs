using System.Text.Json.Serialization;

namespace Hrms.Application.DTOs;

public record StaffPersonalRecordResponse(
    string Id,
    string StaffMemberId,
    DateTime? DateOfBirth,
    string? Gender,
    string? Nationality,
    string? MaritalStatus,
    string MilitaryStatus,
    string? NationalId,
    string? SocialInsuranceNumber,
    string? TaxId,
    string? EmergencyContactName,
    string? EmergencyContactRelationship,
    string? EmergencyContactPhone,
    int DependentsCount,
    string? BankName,
    string? BankAccountNumber,
    string? Iban,
    string? SwiftCode,
    string MedicalFitnessStatus,
    DateTime? MedicalCertificateExpiryDate,
    string? MedicalRestrictions,
    string? Notes,
    bool IsMasked,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

/// <summary>
/// Create/update staff personal and statutory record request DTO.
/// Contract for sensitive PII fields (<c>NationalId</c>, <c>SocialInsuranceNumber</c>, <c>TaxId</c>,
/// <c>BankAccountNumber</c>, <c>Iban</c>):
/// - Omitted fields (absent from the JSON payload) preserve existing persisted values via <see cref="ProvidedFields"/>.
/// - Explicit clearing requires <see cref="ClearFields"/> (or an explicit <c>null</c>/<c>""</c> value) by a caller
///   holding <c>personal-records.view-sensitive</c>.
/// </summary>
public sealed class UpsertStaffPersonalRecordRequest
{
    private readonly HashSet<string> _providedFields = new(StringComparer.OrdinalIgnoreCase);

    private string? _nationalId;
    private string? _socialInsuranceNumber;
    private string? _taxId;
    private string? _bankAccountNumber;
    private string? _iban;

    [JsonConstructor]
    public UpsertStaffPersonalRecordRequest() { }

    public UpsertStaffPersonalRecordRequest(
        DateTime? DateOfBirth,
        string? Gender,
        string? Nationality,
        string? MaritalStatus,
        string? MilitaryStatus,
        string? NationalId,
        string? SocialInsuranceNumber,
        string? TaxId,
        string? EmergencyContactName,
        string? EmergencyContactRelationship,
        string? EmergencyContactPhone,
        int DependentsCount,
        string? BankName,
        string? BankAccountNumber,
        string? Iban,
        string? SwiftCode,
        string? MedicalFitnessStatus,
        DateTime? MedicalCertificateExpiryDate,
        string? MedicalRestrictions,
        string? Notes,
        IReadOnlyList<string>? ClearFields = null
    )
    {
        this.DateOfBirth = DateOfBirth;
        this.Gender = Gender;
        this.Nationality = Nationality;
        this.MaritalStatus = MaritalStatus;
        this.MilitaryStatus = MilitaryStatus;
        this.NationalId = NationalId;
        this.SocialInsuranceNumber = SocialInsuranceNumber;
        this.TaxId = TaxId;
        this.EmergencyContactName = EmergencyContactName;
        this.EmergencyContactRelationship = EmergencyContactRelationship;
        this.EmergencyContactPhone = EmergencyContactPhone;
        this.DependentsCount = DependentsCount;
        this.BankName = BankName;
        this.BankAccountNumber = BankAccountNumber;
        this.Iban = Iban;
        this.SwiftCode = SwiftCode;
        this.MedicalFitnessStatus = MedicalFitnessStatus;
        this.MedicalCertificateExpiryDate = MedicalCertificateExpiryDate;
        this.MedicalRestrictions = MedicalRestrictions;
        this.Notes = Notes;
        this.ClearFields = ClearFields;
    }

    public DateTime? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Nationality { get; set; }
    public string? MaritalStatus { get; set; }
    public string? MilitaryStatus { get; set; }

    public string? NationalId
    {
        get => _nationalId;
        set
        {
            _nationalId = value;
            _providedFields.Add(nameof(NationalId));
        }
    }

    public string? SocialInsuranceNumber
    {
        get => _socialInsuranceNumber;
        set
        {
            _socialInsuranceNumber = value;
            _providedFields.Add(nameof(SocialInsuranceNumber));
        }
    }

    public string? TaxId
    {
        get => _taxId;
        set
        {
            _taxId = value;
            _providedFields.Add(nameof(TaxId));
        }
    }

    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactRelationship { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public int DependentsCount { get; set; }
    public string? BankName { get; set; }

    public string? BankAccountNumber
    {
        get => _bankAccountNumber;
        set
        {
            _bankAccountNumber = value;
            _providedFields.Add(nameof(BankAccountNumber));
        }
    }

    public string? Iban
    {
        get => _iban;
        set
        {
            _iban = value;
            _providedFields.Add(nameof(Iban));
        }
    }

    public string? SwiftCode { get; set; }
    public string? MedicalFitnessStatus { get; set; }
    public DateTime? MedicalCertificateExpiryDate { get; set; }
    public string? MedicalRestrictions { get; set; }
    public string? Notes { get; set; }

    /// <summary>
    /// Optional explicit list of sensitive fields to clear (e.g. "NationalId", "Iban").
    /// Requires <c>personal-records.view-sensitive</c>.
    /// </summary>
    public IReadOnlyList<string>? ClearFields { get; set; }

    /// <summary>
    /// Tracks which sensitive properties were present in the deserialized JSON body so omitted fields are preserved.
    /// </summary>
    [JsonIgnore]
    public IReadOnlySet<string> ProvidedFields => _providedFields;
}
