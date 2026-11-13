using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command for admin to update their own B2B enterprise profile (self-service) and custom fields.
/// </summary>
public sealed record UpdateAccountDossierCommand(
    Guid AdminId,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Bio = null,
    bool? IsAvailableForOperations = null,
    string? StaffCode = null,
    string? ClubAffiliation = null,
    string? ActiveBranchName = null,
    string? AdminSettingsJson = null,
    IReadOnlyDictionary<string, object?>? CustomFields = null,
    string? Email = null,
    string? Username = null
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["AccountDossier:"];
}
