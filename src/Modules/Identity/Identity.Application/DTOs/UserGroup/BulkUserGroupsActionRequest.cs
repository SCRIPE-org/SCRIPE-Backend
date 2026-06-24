namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Data transfer object representing a bulk user groups action request.
/// </summary>
public class BulkUserGroupsActionRequest
{
    public List<string> Ids { get; set; } = new();
    public bool CascadeAdmins { get; set; }
}
