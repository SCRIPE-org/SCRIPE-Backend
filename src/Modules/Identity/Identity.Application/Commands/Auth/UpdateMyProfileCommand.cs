using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command for admin to update their own profile (self-service).
/// Unlike UpdateAdminCommand, this uses Guid AdminId from JWT (not encrypted string)
/// and allows updating personal info, sports credentials, and operational availability.
/// </summary>
public sealed record UpdateMyProfileCommand(
    Guid AdminId,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Bio = null,
    bool? IsAvailableForOperations = null,
    string? CoachingLicensesJson = null,
    string? TacticalPhilosophyJson = null,
    string? StaffCode = null,
    string? ClubAffiliation = null,
    string? ActiveBranchName = null,
    string? AdminSettingsJson = null
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["MyProfile:"];
}
