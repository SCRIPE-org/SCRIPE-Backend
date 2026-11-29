using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Leads;

/// <summary>
/// Request payload for creating a new CRM Lead.
/// Supports both legacy fields and D1=B submission fields.
/// </summary>
public sealed record CreateLeadRequestDto(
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
    string? AssignedTeamId = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null
);
