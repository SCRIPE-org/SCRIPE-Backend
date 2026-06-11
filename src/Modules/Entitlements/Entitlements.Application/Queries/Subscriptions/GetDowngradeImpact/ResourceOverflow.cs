using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;

/// <summary>
/// Describes a single resource type that would overflow after downgrade.
/// </summary>
public sealed record ResourceOverflow(
    /// <summary>Entity name key for localization (e.g. "admin", "role")</summary>
    string ResourceType,
    /// <summary>Feature name that defines the limit (e.g. "Identity.Admins.MaxPerTenant")</summary>
    string FeatureName,
    /// <summary>Current count of this resource for the tenant</summary>
    int CurrentCount,
    /// <summary>Limit defined by the target edition (-1 = unlimited)</summary>
    int NewLimit,
    /// <summary>Number of excess items (CurrentCount - NewLimit), only when > 0</summary>
    int OverflowCount
);
