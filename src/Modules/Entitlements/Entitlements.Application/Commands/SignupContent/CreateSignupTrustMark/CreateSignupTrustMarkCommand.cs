using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.SignupContent.CreateSignupTrustMark;

/// <summary>Creates a new trust mark on the signup welcome screen.</summary>
/// <summary>
/// Represents the CreateSignupTrustMarkCommand type.
/// </summary>
public sealed record CreateSignupTrustMarkCommand(
    string Key,
    string Kind,
    string LabelEn,
    string LabelAr,
    string? IconKey,
    string? AssetUrl,
    bool IsRealData
) : ICommand<string>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
