namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request to transfer IsProtected flag from the current admin to another
/// </summary>
public sealed record TransferProtectionRequest(string TargetAdminId);
