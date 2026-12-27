namespace Identity.Application.DTOs.Account;

/// <summary>
/// Represents an operational branch option bound to the authenticated operator's tenant workspace.
/// </summary>
public sealed record AccountBranchOptionDto(string BranchId, string BranchName, bool IsCurrent);
