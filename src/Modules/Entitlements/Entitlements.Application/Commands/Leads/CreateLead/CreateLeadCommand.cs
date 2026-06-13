using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Leads.CreateLead;

/// <summary>
/// Create a new sales lead from the admin CRM panel.
///
/// Unlike SubmitContactSalesLeadCommand (which comes from the public signup wizard),
/// this command:
///   - Sets Source = LeadSource.Admin
///   - Skips the daily cap and deduplication guard (admin knows what they're doing)
///   - Allows setting an initial status (defaults to New)
///   - Logs a "Created by admin" activity entry
/// </summary>
public sealed record CreateLeadCommand(
    string CompanyName,
    string ContactName,
    string Email,
    string? Phone = null,
    string? EditionKey = null,
    string? Message = null,
    string? Notes = null,
    string? BusinessType = null,
    string? TeamSize = null,
    string? PrimaryPriority = null
) : ICommand<string>; // Returns encrypted lead ID
