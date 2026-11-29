namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Request DTO for activating or deactivating a department.
/// </summary>
public sealed class UpdateDepartmentStatusRequest
{
    public bool IsActive { get; set; }
    public byte[]? RowVersion { get; set; }
}
