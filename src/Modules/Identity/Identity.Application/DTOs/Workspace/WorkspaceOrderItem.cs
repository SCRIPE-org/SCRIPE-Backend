namespace Identity.Application.DTOs.Workspace;

/// <summary>
/// Single workspace with its new sort order.
/// </summary>
public sealed record WorkspaceOrderItem(string Id, int SortOrder);
