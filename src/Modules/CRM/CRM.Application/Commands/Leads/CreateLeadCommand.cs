using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Leads;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Command to create a new CRM Lead under authenticated tenant context with D4 ownership.
/// Supports both legacy fields and D1=B submission fields.
/// </summary>
public sealed record CreateLeadCommand(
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
    Guid? AssignedTeamId = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? IdempotencyKey = null
)
    : ICommand<CrmLeadDto>,
        IRequireFeature,
        IHasRestrictableFields,
        Core.Application.Idempotency.IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public bool RequiresIdempotencyKey => true;
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.leads";
}
