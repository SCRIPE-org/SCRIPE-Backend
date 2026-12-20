using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.RefreshOnboardingLink;

namespace Entitlements.Application.Commands.Connect.RefreshOnboardingLink;

/// <summary>
/// Generate a fresh onboarding link for a tenant whose link has expired.
/// </summary>
public sealed record RefreshOnboardingLinkCommand(string TenantId)
    : ICommand<string>,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "stripe_connect.update";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
