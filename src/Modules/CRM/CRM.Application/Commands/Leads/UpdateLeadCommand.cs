using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Command to update an existing CRM Lead with optimistic concurrency, terminal state protection,
/// and optional durable idempotency.
/// </summary>
public sealed record UpdateLeadCommand(
    string LeadId,
    string? Title = null,
    string? FirstName = null,
    string? LastName = null,
    string? SubmissionCompanyName = null,
    string? SubmissionContactName = null,
    string? CompanyName = null,
    string? Email = null,
    string? SubmissionEmail = null,
    string? Phone = null,
    string? SubmissionPhone = null,
    string? SubmissionMessage = null,
    string? Source = null,
    string? SourceCode = null,
    string? SourceReference = null,
    decimal? EstimatedValue = null,
    [property: RestrictableFieldAlias("CurrencyCode")] string? Currency = null,
    string? Notes = null,
    bool MarkWorking = false,
    string ExpectedRowVersion = "",
    LeadStatus? TargetStatus = null,
    string? IdempotencyKey = null
)
    : ICommand<CrmLeadDto>,
        IInvalidatesCache,
        IRequireFeature,
        IHasRestrictableFields,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
    public string RestrictableResource => "crm.leads";
}
