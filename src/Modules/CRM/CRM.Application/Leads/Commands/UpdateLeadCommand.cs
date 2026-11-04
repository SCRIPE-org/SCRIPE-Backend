using AstraFlow.Mediator;
using Core.Application.Abstractions;
using CRM.Application.Leads.DTOs;
using CRM.Domain.Enums;

namespace CRM.Application.Leads.Commands;

/// <summary>
/// Command to update an existing CRM Lead with optimistic concurrency and terminal state protection.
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
    string? Currency = null,
    string? Notes = null,
    bool MarkWorking = false,
    string ExpectedRowVersion = "",
    LeadStatus? TargetStatus = null
) : ICommand<CrmLeadDto>, IRequireFeature, IHasRestrictableFields
{
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.leads";
}
