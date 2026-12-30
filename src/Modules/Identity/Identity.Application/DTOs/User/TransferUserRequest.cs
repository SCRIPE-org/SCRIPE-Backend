namespace Identity.Application.DTOs.User;

/// <summary>
/// Transfer user request
/// </summary>
public sealed record TransferUserRequest(string? TargetTenantId, string TargetRoleId);
