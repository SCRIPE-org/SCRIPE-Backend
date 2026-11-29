namespace Academy.Application.Security;

/// <summary>
/// Canonical role template catalog for the SCRIPE Academy module.
/// Defines the 8 standard business personas and their authoritative PBAC permissions.
/// Enforces that role names are templates/labels only; server authorization is always
/// evaluated against granular permission grants, never by hardcoding role names.
/// </summary>
public static class AcademyRoleTemplateCatalog
{
    public const string TenantOwner = "TENANT_OWNER";
    public const string TenantAdmin = "TENANT_ADMIN";
    public const string AcademyDirector = "ACADEMY_DIRECTOR";
    public const string AcademyAdmin = "ACADEMY_ADMIN";
    public const string HeadCoach = "HEAD_COACH";
    public const string Coach = "COACH";
    public const string SpecialistStaff = "SPECIALIST_STAFF";
    public const string FinanceOperator = "FINANCE_OPERATOR";

    public static readonly IReadOnlyList<string> AllRoleCodes = new[]
    {
        TenantOwner,
        TenantAdmin,
        AcademyDirector,
        AcademyAdmin,
        HeadCoach,
        Coach,
        SpecialistStaff,
        FinanceOperator
    };

    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> RolePermissions =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            [TenantOwner] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "branches.view",
                "branches.scope-override",
                "academy-overview.view",
                "academy-athletes.view",
                "academy-athletes.create",
                "academy-athletes.update",
                "academy-athletes.delete",
                "academy-programs.view",
                "academy-programs.create",
                "academy-programs.update",
                "academy-programs.delete",
                "academy-offerings.view",
                "academy-offerings.create",
                "academy-offerings.update",
                "academy-offerings.delete",
                "academy-trials.view",
                "academy-trials.create",
                "academy-trials.update",
                "academy-trials.review",
                "academy-trials.delete",
                "academy-enrollments.view",
                "academy-enrollments.create",
                "academy-enrollments.update",
                "academy-enrollments.cancel",
                "academy-enrollments.transfer",
                "academy-enrollments.override",
                "academy-enrollments.commercial-override",
                "academy-groups.view",
                "academy-groups.create",
                "academy-groups.update",
                "academy-groups.delete",
                "academy-sessions.view",
                "academy-sessions.view-all",
                "academy-sessions.create",
                "academy-sessions.update",
                "academy-sessions.cancel",
                "academy-attendance.view",
                "academy-attendance.record",
                "academy-attendance.override",
                "academy-locations.view",
                "academy-locations.create",
                "academy-locations.update",
                "academy-locations.delete",
                "academy-assessments.view",
                "academy-assessments.record",
                "academy-assessments.update",
                "academy-safeguarding.view"
            },

            [TenantAdmin] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "branches.view",
                "branches.scope-override",
                "academy-overview.view",
                "academy-athletes.view",
                "academy-athletes.create",
                "academy-athletes.update",
                "academy-athletes.delete",
                "academy-programs.view",
                "academy-programs.create",
                "academy-programs.update",
                "academy-programs.delete",
                "academy-offerings.view",
                "academy-offerings.create",
                "academy-offerings.update",
                "academy-offerings.delete",
                "academy-trials.view",
                "academy-trials.create",
                "academy-trials.update",
                "academy-trials.review",
                "academy-trials.delete",
                "academy-enrollments.view",
                "academy-enrollments.create",
                "academy-enrollments.update",
                "academy-enrollments.cancel",
                "academy-enrollments.transfer",
                "academy-enrollments.override",
                "academy-enrollments.commercial-override",
                "academy-groups.view",
                "academy-groups.create",
                "academy-groups.update",
                "academy-groups.delete",
                "academy-sessions.view",
                "academy-sessions.view-all",
                "academy-sessions.create",
                "academy-sessions.update",
                "academy-sessions.cancel",
                "academy-attendance.view",
                "academy-attendance.record",
                "academy-attendance.override",
                "academy-locations.view",
                "academy-locations.create",
                "academy-locations.update",
                "academy-locations.delete",
                "academy-assessments.view",
                "academy-assessments.record",
                "academy-assessments.update",
                "academy-safeguarding.view"
            },

            [AcademyDirector] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "branches.view",
                "branches.scope-override",
                "academy-overview.view",
                "academy-athletes.view",
                "academy-athletes.create",
                "academy-athletes.update",
                "academy-athletes.delete",
                "academy-programs.view",
                "academy-programs.create",
                "academy-programs.update",
                "academy-programs.delete",
                "academy-offerings.view",
                "academy-offerings.create",
                "academy-offerings.update",
                "academy-offerings.delete",
                "academy-trials.view",
                "academy-trials.create",
                "academy-trials.update",
                "academy-trials.review",
                "academy-trials.delete",
                "academy-enrollments.view",
                "academy-enrollments.create",
                "academy-enrollments.update",
                "academy-enrollments.cancel",
                "academy-enrollments.transfer",
                "academy-enrollments.override",
                "academy-enrollments.commercial-override",
                "academy-groups.view",
                "academy-groups.create",
                "academy-groups.update",
                "academy-groups.delete",
                "academy-sessions.view",
                "academy-sessions.view-all",
                "academy-sessions.create",
                "academy-sessions.update",
                "academy-sessions.cancel",
                "academy-attendance.view",
                "academy-attendance.record",
                "academy-attendance.override",
                "academy-locations.view",
                "academy-locations.create",
                "academy-locations.update",
                "academy-locations.delete",
                "academy-assessments.view",
                "academy-assessments.record",
                "academy-assessments.update",
                "academy-safeguarding.view"
            },

            [AcademyAdmin] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "branches.view",
                "academy-overview.view",
                "academy-athletes.view",
                "academy-athletes.create",
                "academy-athletes.update",
                "academy-athletes.delete",
                "academy-programs.view",
                "academy-programs.create",
                "academy-programs.update",
                "academy-offerings.view",
                "academy-offerings.create",
                "academy-offerings.update",
                "academy-trials.view",
                "academy-trials.create",
                "academy-trials.update",
                "academy-enrollments.view",
                "academy-enrollments.create",
                "academy-enrollments.update",
                "academy-enrollments.transfer",
                "academy-groups.view",
                "academy-sessions.view",
                "academy-sessions.view-all",
                "academy-attendance.view",
                "academy-locations.view",
                "academy-locations.create",
                "academy-locations.update",
                "academy-assessments.view"
            },

            [HeadCoach] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "academy-overview.view",
                "academy-athletes.view",
                "academy-athletes.update",
                "academy-programs.view",
                "academy-offerings.view",
                "academy-trials.view",
                "academy-trials.update",
                "academy-trials.review",
                "academy-enrollments.view",
                "academy-enrollments.override",
                "academy-groups.view",
                "academy-groups.create",
                "academy-groups.update",
                "academy-sessions.view",
                "academy-sessions.view-all",
                "academy-sessions.create",
                "academy-sessions.update",
                "academy-sessions.cancel",
                "academy-attendance.view",
                "academy-attendance.record",
                "academy-attendance.override",
                "academy-locations.view",
                "academy-assessments.view",
                "academy-assessments.record",
                "academy-assessments.update"
            },

            [Coach] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "academy-athletes.view",
                "academy-programs.view",
                "academy-offerings.view",
                "academy-groups.view",
                "academy-sessions.view",
                "academy-attendance.view",
                "academy-attendance.record",
                "academy-locations.view",
                "academy-assessments.view",
                "academy-assessments.record",
                "academy-assessments.update"
            },

            [SpecialistStaff] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "academy-athletes.view",
                "academy-athletes.update",
                "academy-programs.view",
                "academy-groups.view",
                "academy-sessions.view",
                "academy-sessions.view-all",
                "academy-attendance.view",
                "academy-locations.view",
                "academy-assessments.view",
                "academy-assessments.record",
                "academy-assessments.update"
            },

            [FinanceOperator] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "academy-overview.view",
                "academy-programs.view",
                "academy-offerings.view",
                "academy-enrollments.view",
                "academy-enrollments.commercial-override"
            }
        };
}
