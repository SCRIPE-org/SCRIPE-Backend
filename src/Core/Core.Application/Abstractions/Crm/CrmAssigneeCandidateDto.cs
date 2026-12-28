namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Tenant CRM assignment candidate. The <c>user</c> kind covers operational users and customer accounts.
/// </summary>
public sealed record CrmAssigneeCandidateDto(
    Guid Id,
    string Kind,
    string DisplayName,
    string? PrimaryRoleOrDepartment,
    string? Email = null
);
