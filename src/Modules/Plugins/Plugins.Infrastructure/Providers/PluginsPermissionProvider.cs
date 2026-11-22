using Core.Application.Abstractions.Seeding;

namespace Plugins.Infrastructure.Providers;

/// <summary>
/// Declares all RBAC permissions for the Plugins module. Includes permissions for
/// catalog browsing, plugin installation, plugin management, definition CRUD,
/// data store access, and execution log viewing.
/// </summary>
public sealed class PluginsPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Plugins";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            new(
                Resource: "plugins_catalog",
                Action: "view",
                DescriptionEn: "Browse the plugin catalog",
                DescriptionAr: "تصفح كتالوج الإضافات",
                NameEn: "View Plugin Catalog",
                NameAr: "عرض كتالوج الإضافات",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.MarketplaceBrowse"
            ),
            new(
                Resource: "plugins_catalog",
                Action: "install",
                DescriptionEn: "Install plugins from the catalog",
                DescriptionAr: "تثبيت الإضافات من الكتالوج",
                NameEn: "Install Plugins",
                NameAr: "تثبيت الإضافات",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.MarketplaceInstall"
            ),
            new(
                Resource: "plugins_catalog",
                Action: "uninstall",
                DescriptionEn: "Uninstall plugins",
                DescriptionAr: "إزالة الإضافات",
                NameEn: "Uninstall Plugins",
                NameAr: "إزالة الإضافات",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.MarketplaceInstall"
            ),
            new(
                Resource: "plugins_installed",
                Action: "view",
                DescriptionEn: "View installed plugins",
                DescriptionAr: "عرض الإضافات المثبتة",
                NameEn: "View Installed Plugins",
                NameAr: "عرض الإضافات المثبتة",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.MarketplaceBrowse"
            ),
            new(
                Resource: "plugins_installed",
                Action: "manage",
                DescriptionEn: "Enable, disable and manage installed plugins",
                DescriptionAr: "تفعيل وتعطيل وإدارة الإضافات المثبتة",
                NameEn: "Manage Installed Plugins",
                NameAr: "إدارة الإضافات المثبتة",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.MarketplaceInstall"
            ),
            new(
                Resource: "plugins_installed",
                Action: "configure",
                DescriptionEn: "Configure installed plugin settings",
                DescriptionAr: "تهيئة إعدادات الإضافات المثبتة",
                NameEn: "Configure Plugins",
                NameAr: "تهيئة الإضافات",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.MarketplaceInstall"
            ),
            // Distinct from "configure" (plugin settings) -- Custom Fields' generic value-write
            // gate hard-checks "{permissionResource}.update" for every registered entity type
            // (SaveEntityCustomFieldValuesCommandHandler.cs:63, design doc D5). Without it,
            // custom field values on an installed-plugin record could never be saved by anyone.
            new(
                Resource: "plugins_installed",
                Action: "update",
                DescriptionEn: "Update custom field values recorded against an installed plugin (does not change plugin settings -- use Configure for that)",
                DescriptionAr: "تحديث قيم الحقول المخصصة المسجلة على إضافة مثبتة (لا يغيّر إعدادات الإضافة، استخدم صلاحية التهيئة لذلك)",
                NameEn: "Update Plugin Custom Fields",
                NameAr: "تحديث الحقول المخصصة للإضافة",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.MarketplaceInstall"
            ),
            new(
                Resource: "plugins_definition",
                Action: "view",
                DescriptionEn: "View plugin definitions (admin registry)",
                DescriptionAr: "عرض تعريفات الإضافات",
                NameEn: "View Plugin Definitions",
                NameAr: "عرض تعريفات الإضافات",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.CustomDevelop"
            ),
            new(
                Resource: "plugins_definition",
                Action: "create",
                DescriptionEn: "Register a new plugin definition (admin only)",
                DescriptionAr: "تسجيل تعريف إضافة جديدة",
                NameEn: "Register Plugin",
                NameAr: "تسجيل إضافة",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.CustomDevelop"
            ),
            new(
                Resource: "plugins_definition",
                Action: "update",
                DescriptionEn: "Update a plugin definition",
                DescriptionAr: "تحديث تعريف الإضافة",
                NameEn: "Update Plugin Definition",
                NameAr: "تحديث تعريف الإضافة",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.CustomDevelop"
            ),
            new(
                Resource: "plugins_definition",
                Action: "delete",
                DescriptionEn: "Delete a plugin definition",
                DescriptionAr: "حذف تعريف الإضافة",
                NameEn: "Delete Plugin Definition",
                NameAr: "حذف تعريف الإضافة",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.CustomDevelop"
            ),
            new(
                Resource: "plugins_data_store",
                Action: "view",
                DescriptionEn: "View plugin data store entries",
                DescriptionAr: "عرض إدخالات مخزن بيانات الإضافة",
                NameEn: "View Plugin Data",
                NameAr: "عرض بيانات الإضافة",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.MarketplaceInstall"
            ),
            new(
                Resource: "plugins_data_store",
                Action: "manage",
                DescriptionEn: "Manage plugin data store entries",
                DescriptionAr: "إدارة إدخالات مخزن بيانات الإضافة",
                NameEn: "Manage Plugin Data",
                NameAr: "إدارة بيانات الإضافة",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.MarketplaceInstall"
            ),
            new(
                Resource: "plugins_execution_logs",
                Action: "view",
                DescriptionEn: "View plugin API execution logs",
                DescriptionAr: "عرض سجلات تنفيذ واجهة برمجة الإضافة",
                NameEn: "View Execution Logs",
                NameAr: "عرض سجلات التنفيذ",
                Category: "Plugins",
                RequiredModule: "Plugins",
                RequiredFeature: "Plugins.MarketplaceBrowse"
            ),
        }.AsReadOnly();
}
