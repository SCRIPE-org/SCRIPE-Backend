using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Leads;

/// <summary>
/// Request payload for updating an existing CRM Lead.
/// </summary>
public sealed record UpdateLeadRequestDto(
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
);
