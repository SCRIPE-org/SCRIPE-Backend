using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Leads.AssignLead;

/// <summary>
/// Assign (or unassign) a sales lead to an admin user for follow-up.
///
/// Rules:
///   - AdminId = null → unassigns the lead (clears the assigned admin).
///   - AdminId = encrypted admin ID → assigns the lead to that admin.
///   - Logs an activity entry of type Assigned.
/// </summary>
public sealed record AssignLeadCommand(
    /// <summary>Encrypted lead ID.</summary>
    string LeadId,

    /// <summary>
    /// Encrypted admin user ID to assign the lead to.
    /// Null = unassign (clear the current assignment).
    /// </summary>
    string? AdminId = null,

    /// <summary>Optional internal note logged with the assignment change.</summary>
    string? Note = null
) : ICommand;
