using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Sends an email verification OTP for an authenticated administrator's account dossier
/// (verifying current email ownership, authorizing username changes, or confirming a new target email).
/// </summary>
public sealed record SendAccountDossierVerificationCommand(
    Guid AdminId,
    string? TargetEmail = null,
    string? Mode = null
) : ICommand<OtpSendResponse>, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
