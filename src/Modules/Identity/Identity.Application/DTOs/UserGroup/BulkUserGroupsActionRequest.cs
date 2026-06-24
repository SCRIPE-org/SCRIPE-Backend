namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Defines utility methods and parameters for the Bulk User Groups Action Request component within the identity, billing, or system layers.
/// </summary>
public class BulkUserGroupsActionRequest
{
    public List<string> Ids { get; set; } = new();
    public bool CascadeAdmins { get; set; }
}
