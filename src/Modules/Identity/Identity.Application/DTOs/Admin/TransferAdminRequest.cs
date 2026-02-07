namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Transfer admin request
/// </summary>
public sealed record TransferAdminRequest(string? TargetTenantId, string TargetRoleId);
