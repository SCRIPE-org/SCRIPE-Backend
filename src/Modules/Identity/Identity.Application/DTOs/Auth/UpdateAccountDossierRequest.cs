using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request DTO for admin updating their own B2B profile and dynamic custom fields.
/// </summary>
public sealed record UpdateAccountDossierRequest(
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [Phone] [MaxLength(20)] string? PhoneNumber,
    [MaxLength(1000)] string? Bio = null,
    bool? IsAvailableForOperations = null,
    [MaxLength(50)] string? StaffCode = null,
    [MaxLength(150)] string? ClubAffiliation = null,
    [MaxLength(150)] string? ActiveBranchName = null,
    [MaxLength(10000)] string? AdminSettingsJson = null,
    IReadOnlyDictionary<string, object?>? CustomFields = null,
    [EmailAddress] [MaxLength(200)] string? Email = null,
    [MaxLength(100)] string? Username = null,
    [MaxLength(16)] string? VerificationOtpCode = null
)
{
    /// <summary>Gets or sets the domain-neutral organization affiliation alias (preferred over <see cref="ClubAffiliation"/>).</summary>
    [MaxLength(150)]
    public string? OrganizationAffiliation { get; init; }

    /// <summary>Gets or sets the encrypted identifier of the selected active operational branch.</summary>
    [MaxLength(256)]
    public string? ActiveBranchId { get; init; }

    /// <summary>Gets or sets the optimistic concurrency token for concurrent update protection.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Resolves the effective affiliation value from neutral or legacy fields.</summary>
    public string? ResolveOrganizationAffiliation() => OrganizationAffiliation ?? ClubAffiliation;
}
