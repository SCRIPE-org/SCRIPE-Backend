using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request DTO for admin updating their own profile
/// </summary>
public sealed record UpdateMyProfileRequest(
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [Phone][MaxLength(20)] string? PhoneNumber,
    [MaxLength(1000)] string? Bio = null,
    bool? IsAvailableForOperations = null,
    [MaxLength(4000)] string? CoachingLicensesJson = null,
    [MaxLength(4000)] string? TacticalPhilosophyJson = null,
    [MaxLength(50)] string? StaffCode = null,
    [MaxLength(150)] string? ClubAffiliation = null,
    [MaxLength(150)] string? ActiveBranchName = null,
    [MaxLength(10000)] string? AdminSettingsJson = null
)
{ public byte[]? RowVersion { get; set; } }
