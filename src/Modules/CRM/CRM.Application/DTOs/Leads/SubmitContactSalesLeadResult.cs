using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace CRM.Application.DTOs.Leads;

/// <summary>
/// Returned after successful lead submission (new or deduplicated).
/// </summary>
public sealed record SubmitContactSalesLeadResult(
    /// <summary>Encrypted lead ID (for client reference).</summary>
    string LeadId,
    /// <summary>True when an existing lead was returned (deduplication hit).</summary>
    bool IsDuplicate
);
