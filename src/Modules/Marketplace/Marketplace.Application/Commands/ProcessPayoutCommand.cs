using Core.Application.Common;

namespace Marketplace.Application.Commands;

// ═══════════════════════════════════════════════════════════════════════════════
//  PAYOUT COMMANDS
//  All payout commands are platform-admin operations (AdminOnly).
// ═══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Triggers payout processing for a specific developer payout record.
/// Transitions the payout from Pending → Processing → Completed.
/// This is a platform-admin action — not exposed to developer self-service.
/// </summary>
public sealed record ProcessPayoutCommand(
    /// <summary>The unique identifier of the DeveloperPayout to process.</summary>
    Guid PayoutId,
    /// <summary>Optional external payment reference (bank transfer ID, etc.).</summary>
    string? ExternalReference
) : ICommand<bool>, IRequireFeature
{
    public string RequiredFeatureName => "Marketplace.Enabled";
}
