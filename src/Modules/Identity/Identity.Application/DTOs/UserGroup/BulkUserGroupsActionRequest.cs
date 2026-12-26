namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Request DTO for executing bulk enable, disable, or delete actions across multiple user groups.
/// </summary>
public class BulkUserGroupsActionRequest
{
    /// <summary>Gets or sets the list of encrypted user group identifiers targeted by the bulk action.</summary>
    public List<string> Ids { get; set; } = new();

    /// <summary>Gets or sets a value indicating whether the action should cascade to operational users in the groups.</summary>
    public bool CascadeUsers { get; set; }
}
