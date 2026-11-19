using Core.Application.Abstractions.Seeding;

namespace DataTransfer.Infrastructure.Providers;

/// <summary>
/// DataTransfer module menu provider — places Data Exchange Studio history and presets
/// under the Administration workspace.
/// </summary>
public sealed class DataTransferMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "DataTransfer";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "admin",
            NameEn: "Administration",
            NameAr: "الإدارة",
            Icon: "ShieldCheck",
            SortOrder: 1,
            ColorHue: 270,
            ColorChroma: 0.22,
            HomeRoute: "/overview"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "data-transfer-group",
                NameEn: "Data Exchange",
                NameAr: "تبادل البيانات",
                Icon: "ArrowLeftRight",
                SortOrder: 85,
                Resource: "datatransfer.jobs.view",
                FeatureFlag: "DataTransfer.Access",
                RequiresTenantContext: true,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "data-transfer-entities",
                        NameEn: "Entity Catalog & Quotas",
                        NameAr: "كتالوج الكيانات والحصص",
                        Icon: "Database",
                        Route: "/data-exchange",
                        Resource: "datatransfer.jobs.view",
                        FeatureFlag: "DataTransfer.Access",
                        SortOrder: 1,
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "data-transfer-jobs",
                        NameEn: "Execution History",
                        NameAr: "سجل التنفيذ",
                        Icon: "History",
                        Route: "/data-exchange/jobs",
                        Resource: "datatransfer.jobs.view",
                        FeatureFlag: "DataTransfer.Access",
                        SortOrder: 2,
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "data-transfer-presets",
                        NameEn: "Saved Mapping Presets",
                        NameAr: "قوالب المطابقة المحفوظة",
                        Icon: "SlidersHorizontal",
                        Route: "/data-exchange/presets",
                        Resource: "datatransfer.presets.view",
                        FeatureFlag: "DataTransfer.Access",
                        SortOrder: 3,
                        RequiresTenantContext: true
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
