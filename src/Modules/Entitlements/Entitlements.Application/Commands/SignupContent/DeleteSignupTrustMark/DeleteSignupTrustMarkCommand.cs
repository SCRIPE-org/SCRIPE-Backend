using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.SignupContent.DeleteSignupTrustMark;

/// <summary>Soft-deletes a non-system trust mark.</summary>
/// <summary>
/// Represents the DeleteSignupTrustMarkCommand type.
/// </summary>
public sealed record DeleteSignupTrustMarkCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SignupTrustMark:"];
}
