using System.ComponentModel.DataAnnotations;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.DTOs;

/// <summary>Request body for assigning an edition to a tenant.</summary>
public sealed record AssignEditionRequest
{
    [Required]
    public string EditionId { get; init; } = string.Empty;

    /// <summary>Type of subscription (Lifetime, Monthly, Yearly, Trial).</summary>
    public SubscriptionType Type { get; init; } = SubscriptionType.Lifetime;

    /// <summary>Optional end date for trials or limited subscriptions.</summary>
    public DateTime? EndDate { get; init; }
}

/// <summary>Request body for changing a tenant's edition.</summary>
public sealed record ChangeEditionRequest
{
    /// <summary>Encrypted Edition ID to switch to.</summary>
    [Required]
    public string EditionId { get; init; } = string.Empty;
}
