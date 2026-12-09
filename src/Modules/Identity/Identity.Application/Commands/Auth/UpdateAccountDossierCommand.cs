using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;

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
    string? Username = null,
    string? VerificationOtpCode = null
)
    : ICommand<AccountDossierDto>,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the encrypted identifier of the selected active operational branch.</summary>
    public string? ActiveBranchId { get; init; }

    /// <summary>Gets or sets the optimistic concurrency token for the admin record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when an account dossier is updated.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountDossier:", "Admin:"];
}
