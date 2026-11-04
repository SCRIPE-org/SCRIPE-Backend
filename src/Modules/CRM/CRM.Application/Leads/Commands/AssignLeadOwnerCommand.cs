using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Idempotency;
using CRM.Application.Leads.DTOs;

namespace CRM.Application.Leads.Commands;

/// <summary>
/// Command to assign an owner user or team to a CRM Lead with optimistic concurrency,
/// durable idempotency, and D4 RLS.
/// </summary>
public sealed record AssignLeadOwnerCommand(
    string LeadId,
    string OwnerUserId,
    string? OwnerTeamId = null,
    string? AssignmentReason = null,
    string ExpectedRowVersion = "",
    string? IdempotencyKey = null
) : ICommand<CrmLeadDto>, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.leads";
}
