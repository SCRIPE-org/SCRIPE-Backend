namespace Identity.Application.DTOs.Account;

/// <summary>
/// Request payload for <c>PUT /api/v1/account/preferences/workspace-entries/{workspaceKey}</c>.
/// </summary>
/// <param name="Target">Structured menu leaf target token in <c>menu:&lt;slug&gt;</c> format.</param>
/// <param name="RowVersion">Optional optimistic concurrency token for idempotent updates.</param>
public sealed record SetAdminWorkspaceEntryRequest(string Target, byte[]? RowVersion = null);
