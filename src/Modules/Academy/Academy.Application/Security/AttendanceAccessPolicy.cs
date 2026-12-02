using Core.Application.Abstractions;

namespace Academy.Application.Security;

/// <summary>Attendance grants are evaluated within the authorized training-session assignment scope.</summary>
public static class AttendanceAccessPolicy
{
    public const string View = "academy-attendance.view";
    public const string Record = "academy-attendance.record";
    public const string Override = "academy-attendance.override";

    public static SessionPermissionScope GetScope(ICurrentUser user, string permission) =>
        SessionAccessPolicy.GetScope(user, permission, SessionAccessPolicy.ViewAll);
}
