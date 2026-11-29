using Core.Application.Abstractions.Seeding;

namespace SportsCore.Infrastructure.Providers;

/// <summary>
/// Sovereign permission provider for the SportsCore Shared Kernel.
/// Permissions require <c>RequiredModule = "SportsCore"</c> and <c>RequiredFeature = "SportsCore.Enabled"</c>,
/// remaining independent of <c>Academy.Enabled</c>.
/// </summary>
public sealed class SportsCorePermissionProvider : IModulePermissionProvider
{
    private static readonly string[] DefaultSportReaderRoles =
    [
        "TENANT_OWNER",
        "TENANT_ADMIN",
        "ACADEMY_DIRECTOR",
        "ACADEMY_ADMIN",
        "HEAD_COACH",
        "COACH",
        "SPECIALIST_STAFF",
        "FINANCE_OPERATOR",
        "CRM_SALES_REP",
        "CRM_SALES_MANAGER",
        "CRM_SALES_OPS_ADMIN",
        "CRM_MANAGER",
    ];

    private static readonly string[] DefaultSportAdminRoles =
    [
        "TENANT_OWNER",
        "TENANT_ADMIN",
    ];

    /// <inheritdoc />
    public string ModuleName => "SportsCore";

    /// <inheritdoc />
    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        [
            new(
                Resource: "sports-core.sports",
                Action: "view",
                DescriptionEn: "View canonical sports and sport disciplines catalog.",
                DescriptionAr: "عرض كتالوج الرياضات والتخصصات الرياضية القياسية.",
                NameEn: "View Sports Catalog",
                NameAr: "عرض كتالوج الرياضات",
                Category: "Sports Core",
                RequiredModule: "SportsCore",
                RequiredFeature: "SportsCore.Enabled",
                DefaultRoles: DefaultSportReaderRoles
            ),
            new(
                Resource: "sports-core.sports",
                Action: "manage",
                DescriptionEn: "Manage canonical sports and disciplines taxonomy configuration.",
                DescriptionAr: "إدارة وتكوين تصنيف الرياضات والتخصصات القياسية.",
                NameEn: "Manage Sports Catalog",
                NameAr: "إدارة كتالوج الرياضات",
                Category: "Sports Core",
                RequiredModule: "SportsCore",
                RequiredFeature: "SportsCore.Enabled",
                DefaultRoles: DefaultSportAdminRoles
            ),
        ];
}
