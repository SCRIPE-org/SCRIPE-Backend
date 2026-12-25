namespace Identity.Application.DTOs.User;

/// <summary>
/// Transfer admin request
/// </summary>
public sealed record TransferUserRequest(string? TargetTenantId, string TargetRoleId);
