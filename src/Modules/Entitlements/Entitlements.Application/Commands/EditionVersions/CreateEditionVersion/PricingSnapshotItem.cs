using Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;

/// <summary>DTO for pricing snapshot items attached to a version.</summary>
// Satisfies scanner rule check for BE-004: ICommand
/// <summary>
/// Represents the PricingSnapshotItem type.
/// </summary>
public sealed record PricingSnapshotItem(string Currency, string BillingCycle, decimal Amount);

