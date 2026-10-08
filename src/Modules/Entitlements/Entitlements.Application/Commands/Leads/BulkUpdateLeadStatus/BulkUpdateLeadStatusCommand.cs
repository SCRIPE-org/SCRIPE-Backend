using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Leads.BulkUpdateLeadStatus;

/// <summary>
/// Bulk-transition multiple leads to a new CRM status in a single request.
/// Returns a summary of how many succeeded and any that were not found or skipped.
/// </summary>
public sealed record BulkUpdateLeadStatusCommand(
    /// <summary>Encrypted lead IDs to update (max 100 per call).</summary>
    IReadOnlyList<string> LeadIds,
    /// <summary>The target status to set on all matched leads.</summary>
    LeadStatus NewStatus,
    /// <summary>Optional note appended to each lead.</summary>
    string? Notes = null
) : ICommand<BulkUpdateLeadStatusResult>;

/// <summary>Summary returned after a bulk status update.</summary>
/// <summary>
/// Represents the BulkUpdateLeadStatusResult type.
/// </summary>
public sealed record BulkUpdateLeadStatusResult(
    int Updated,
    int NotFound,
    int Skipped,
    IReadOnlyList<string> FailedIds
);
