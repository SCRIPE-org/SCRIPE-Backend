using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Test the connection to an identity provider's authority.
/// </summary>
public sealed record TestIdentityProviderConnectionCommand(string Id)
    : ICommand<Identity.Application.DTOs.IdentityProvider.TestConnectionResult>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Explicit tenant scope (platform admin tenant-scoped endpoints only); null = caller's own scope.</summary>
    public Guid? TargetTenantId { get; init; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when provider diagnostics change.</summary>
    public string[] CachePrefixesToInvalidate => ["IdentityProvider:"];
}
