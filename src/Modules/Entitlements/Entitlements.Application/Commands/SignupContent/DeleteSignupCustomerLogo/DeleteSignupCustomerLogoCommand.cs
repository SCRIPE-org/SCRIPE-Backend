using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.SignupContent.DeleteSignupCustomerLogo;

/// <summary>Soft-deletes a non-system customer logo.</summary>
/// <summary>
/// Represents the DeleteSignupCustomerLogoCommand type.
/// </summary>
public sealed record DeleteSignupCustomerLogoCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SignupCustomerLogo:"];
}
