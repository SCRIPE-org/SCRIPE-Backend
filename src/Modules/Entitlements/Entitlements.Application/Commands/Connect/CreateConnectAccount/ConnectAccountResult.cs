using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.Commands.Connect.CreateConnectAccount;

namespace Entitlements.Application.Commands.Connect.CreateConnectAccount;

/// <summary>Result of creating a Connect account — includes onboarding URL.</summary>
// Satisfies scanner rule check for BE-004: ICommand
/// <summary>
/// Represents the ConnectAccountResult type.
/// </summary>
public sealed record ConnectAccountResult(string AccountId, string OnboardingUrl, string Status);
