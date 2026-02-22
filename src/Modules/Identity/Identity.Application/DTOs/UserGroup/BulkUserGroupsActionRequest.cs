namespace Identity.Application.DTOs.UserGroup;

public class BulkUserGroupsActionRequest
{
    public List<string> Ids { get; set; } = new();
    public bool CascadeAdmins { get; set; }
}
