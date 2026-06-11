
using Core.Application.Common;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Service to validate the 'Child <= Parent Iron Law' constraint.
/// Ensures that a child tenant's effective features never exceed the features granted to its parent tenant.
/// </summary>
public interface IEditionConstraintValidator
{
    /// <summary>
    /// Validates that the requested target features do not exceed the limits of the parent tenant's active subscription.
    /// </summary>
    /// <param name="parentTenantId">The ID of the parent tenant, if any (null for root tenants).</param>
    /// <param name="targetFeatures">The specific feature values being evaluated (e.g. from a new custom Edition, or an override).</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Result indicating success or validation error details.</returns>
    Task<Result> ValidateAgainstParentAsync(
        Guid? parentTenantId,
        Dictionary<string, string> targetFeatures,
        CancellationToken ct = default
    );

    /// <summary>
    /// Validates that standard assigning of a specific edition to a child tenant doesn't exceed the parent's limits.
    /// </summary>
    Task<Result> ValidateEditionAssignmentAsync(
        Guid? parentTenantId,
        Guid editionId,
        CancellationToken ct = default
    );
}
