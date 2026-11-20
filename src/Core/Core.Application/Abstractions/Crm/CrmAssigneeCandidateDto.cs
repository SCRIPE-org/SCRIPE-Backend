namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Tenant-scoped user/admin or organizational team candidate eligible for CRM ownership or follow-up assignment.
/// </summary>
public sealed record CrmAssigneeCandidateDto(
    Guid Id,
    string Kind,
    string DisplayName,
    string? PrimaryRoleOrDepartment,
    string? Email = null
);
