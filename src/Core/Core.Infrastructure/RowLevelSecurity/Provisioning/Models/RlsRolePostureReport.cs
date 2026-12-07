namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// Runtime database principal RLS privilege posture report (serialized to camelCase JSON
/// matching <c>RlsRolePosture</c> in <c>scripe db rls</c>).
/// </summary>
public sealed record RlsRolePostureReport(
    string RoleName,
    string Provider,
    bool IsSuperuser,
    bool CanBypassRls,
    bool IsRestricted
);
