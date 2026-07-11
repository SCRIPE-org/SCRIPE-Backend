namespace OrganizationCore.Application.DTOs;

/// <summary>
      /// Department detail response DTO
      /// </summary>
public sealed record DepartmentResponse(
string Id,
string Name,
Guid BranchId,
Guid? ParentDepartmentId,
DateTime CreatedAt,
DateTime? ModifiedAt
);