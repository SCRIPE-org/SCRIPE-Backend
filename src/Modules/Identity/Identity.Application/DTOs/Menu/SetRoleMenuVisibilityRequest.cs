namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Request DTO for setting role-menu visibility.
/// </summary>
public sealed record SetRoleMenuVisibilityRequest(string RoleId, string MenuItemId, bool IsVisible)
{
    /// <summary>Gets or sets the optimistic concurrency token for the menu visibility update.</summary>
    public byte[]? RowVersion { get; set; }
}
