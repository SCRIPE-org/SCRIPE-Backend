using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Leads;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Atomically claims an unassigned CRM lead (<c>OwnerUserId == null</c>) for the calling user.
/// Requires <c>crm.leads.triage_unassigned</c> and verifies Option D record visibility.
/// </summary>
public sealed record ClaimUnassignedLeadCommand(
    string LeadId,
    string? ExpectedRowVersion = null,
    string? IdempotencyKey = null
) : ICommand<CrmLeadDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}
