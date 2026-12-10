using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Internal persona specification record shared across development persona seeders.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private sealed record DepartmentalPersona(
        Guid AdminId,
        Guid RoleId,
        string RoleSuffix,
        string RoleNameEn,
        string RoleNameAr,
        string RoleDescEn,
        string RoleDescAr,
        string Username,
        string Email,
        string FirstName,
        string LastName,
        string PhoneNumber,
        Func<Permission, bool> PermissionSelector,
        bool IsSuspended = false
    );

    private static IReadOnlyList<(
        string Suffix,
        string NameEn,
        string NameAr,
        string DescEn,
        string DescAr,
        Func<Permission, bool> Selector
    )> GetAllDepartmentalRoleTemplates() =>
        [
            .. GetOpsAndCoachingRoleTemplates(),
            .. GetFrontDeskAndMedRoleTemplates(),
            .. GetFinanceAndEngRoleTemplates(),
            .. GetSecurityComplianceMediaRoleTemplates(),
            .. GetRetailItAndCrmRoleTemplates(),
            .. GetCrmRoleTemplates(),
        ];
}
