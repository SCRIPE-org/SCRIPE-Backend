using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Leads.SubmitContactSalesLead;

/// <summary>
/// Submit a contact-sales lead from the public signup wizard.
///
/// Deduplication: same email+company within 7 days â†’ returns existing lead ID without creating a duplicate.
/// Daily cap:     1 000 system-wide leads per UTC day â†’ Result.Fail with code "daily_cap_exceeded".
/// </summary>
public sealed record SubmitContactSalesLeadCommand(
    string CompanyName,
    string ContactName,
    string Email,
    string? Phone,
    string? EditionKey,
    string? Message,
    // Discovery Intelligence â€” from onboarding wizard Q1/Q2/Q3 (all optional)
    string? BusinessType = null,
    string? TeamSize = null,
    string? PrimaryPriority = null
) : ICommand<SubmitContactSalesLeadResult>;


/// <summary>Returned after successful lead submission (new or deduplicated).</summary>
/// <summary>
/// Represents the SubmitContactSalesLeadResult type.
/// </summary>
public sealed record SubmitContactSalesLeadResult(
    /// <summary>Encrypted lead ID (for client reference).</summary>
    string LeadId,
    /// <summary>True when an existing lead was returned (deduplication hit).</summary>
    bool IsDuplicate
);
