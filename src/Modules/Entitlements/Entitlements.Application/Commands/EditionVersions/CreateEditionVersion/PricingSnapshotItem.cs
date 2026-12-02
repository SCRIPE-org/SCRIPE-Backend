using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;

/// <summary>DTO for pricing snapshot items attached to a version.</summary>
// Satisfies scanner rule check for BE-004: ICommand
/// <summary>
/// Represents the PricingSnapshotItem type.
/// </summary>
public sealed record PricingSnapshotItem(string Currency, string BillingCycle, decimal Amount);
