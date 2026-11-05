using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace CRM.Application.Leads.Commands.SubmitContactSalesLead;

/// <summary>
/// Submit a contact-sales lead from the public signup wizard or marketing website.
/// Deduplication: same email+company within 7 days returns existing lead ID without duplicate creation.
/// Daily cap: 1 000 system-wide leads per UTC day -> Result.Fail with code "daily_cap_exceeded".
/// </summary>
public sealed record SubmitContactSalesLeadCommand(
    string CompanyName,
    string ContactName,
    string Email,
    string? Phone,
    string? EditionKey,
    string? Message,
    // Discovery Intelligence from onboarding wizard Q1/Q2/Q3 (optional)
    string? BusinessType = null,
    string? TeamSize = null,
    string? PrimaryPriority = null
) : ICommand<SubmitContactSalesLeadResult>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Returned after successful lead submission (new or deduplicated).
/// </summary>
public sealed record SubmitContactSalesLeadResult(
    /// <summary>Encrypted lead ID (for client reference).</summary>
    string LeadId,
    /// <summary>True when an existing lead was returned (deduplication hit).</summary>
    bool IsDuplicate
);
