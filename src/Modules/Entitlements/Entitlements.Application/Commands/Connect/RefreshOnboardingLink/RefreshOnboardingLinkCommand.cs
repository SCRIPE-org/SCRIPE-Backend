using Entitlements.Application.Commands.Connect.RefreshOnboardingLink;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;

using Core.Application.Common;

namespace Entitlements.Application.Commands.Connect.RefreshOnboardingLink;

/// <summary>
/// Generate a fresh onboarding link for a tenant whose link has expired.
/// </summary>
public sealed record RefreshOnboardingLinkCommand(string TenantId)
    : ICommand<string>;
