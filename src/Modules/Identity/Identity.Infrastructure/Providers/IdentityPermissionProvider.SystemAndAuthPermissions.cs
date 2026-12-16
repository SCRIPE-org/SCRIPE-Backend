using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// System settings, authentication, identity provider, and customization permission declarations.
/// </summary>
public sealed partial class IdentityPermissionProvider
{
    private static IReadOnlyList<PermissionDefinition> GetSystemAndAuthPermissions() =>
        [
            // ═══ SYSTEM MANAGEMENT (2 permissions) ═══
            new PermissionDefinition(
                "system",
                "impersonate",
                "Gain emergency access to the system as a super administrator.",
                "الحصول على وصول طارئ للنظام بصفتك مدير النظام الأعلى.",
                "System Impersonation",
                "انتحال صفة النظام",
                "System Management",
                RequiredFeature: "Identity.Impersonation.Enabled",
                PlatformOnly: true
            ),
            new PermissionDefinition(
                "system",
                "manage_settings",
                "Configure global system parameters (SMTP, Security, etc.).",
                "تكوين معلمات النظام العالمية (SMTP، الأمان، وما إلى ذلك).",
                "System Settings",
                "إعدادات النظام",
                "System Management",
                RequiredFeature: "Tenancy.Settings.Enabled",
                PlatformOnly: true
            ),
            new PermissionDefinition(
                "system_settings",
                "view",
                "View global platform system settings.",
                "عرض إعدادات النظام العالمية للمنصة.",
                "System Settings",
                "إعدادات النظام",
                "System Management",
                RequiredFeature: "Tenancy.Settings.Enabled",
                PlatformOnly: true
            ),
            new PermissionDefinition(
                "system_settings",
                "update",
                "Update global platform system settings.",
                "تحديث إعدادات النظام العالمية للمنصة.",
                "System Settings",
                "إعدادات النظام",
                "System Management",
                RequiredFeature: "Tenancy.Settings.Enabled",
                PlatformOnly: true
            ),
            // ═══ TENANT SETTINGS (2 permissions) ═══
            new PermissionDefinition(
                "tenant_settings",
                "view",
                "View configuration settings for your own tenant.",
                "عرض إعدادات التكوين الخاصة بمستأجرك.",
                "View Tenant Settings",
                "عرض إعدادات المستأجر",
                "Tenant Settings",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            new PermissionDefinition(
                "tenant_settings",
                "update",
                "Modify configuration settings for your own tenant.",
                "تعديل إعدادات التكوين الخاصة بمستأجرك.",
                "Update Tenant Settings",
                "تعديل إعدادات المستأجر",
                "Tenant Settings",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            new PermissionDefinition(
                "tenant_security_policy",
                "update",
                "Modify authentication, password, MFA, lockout, and operational security policies for your own tenant.",
                "تعديل سياسات المصادقة وكلمة المرور والمصادقة الثنائية وقفل الدخول والأمان الخاصة بمؤسستك.",
                "Update Tenant Security Policy",
                "تعديل السياسة الأمنية للمؤسسة",
                "Tenant Settings",
                RequiredFeature: "Tenancy.Settings.Enabled",
                DefaultRoles:
                [
                    "SYSTEM_SUPER_ADMIN",
                    "T_SCRIPE_SA",
                    "T_SCRIPE_IT_SEC",
                    "TENANT_OWNER",
                    "TENANT_ADMIN",
                    "TENANT_SUPER_ADMIN",
                ]
            ),
            // ═══ RECYCLE BIN (2 permissions) ═══
            new PermissionDefinition(
                "recycle_bin",
                "view",
                "View soft-deleted items (tenants, admins, users, roles) in the recycle bin.",
                "عرض العناصر المحذوفة مؤقتاً (المستأجرين، المسؤولين، المستخدمين، الأدوار) في سلة المحذوفات.",
                "View Recycle Bin",
                "عرض سلة المحذوفات",
                "Recycle Bin",
                RequiredFeature: "Identity.RecycleBin.Enabled"
            ),
            new PermissionDefinition(
                "recycle_bin",
                "restore",
                "Restore soft-deleted items from the recycle bin back to active state.",
                "استعادة العناصر المحذوفة مؤقتاً من سلة المحذوفات إلى الحالة النشطة.",
                "Restore Deleted Items",
                "استعادة العناصر المحذوفة",
                "Recycle Bin",
                RequiredFeature: "Identity.RecycleBin.Enabled"
            ),
            // ═══ IDENTITY PROVIDERS (4 permissions) ═══
            new PermissionDefinition(
                "identity_providers",
                "view",
                "View configured OIDC/OAuth2/SAML identity providers.",
                "عرض موفري الهوية OIDC/OAuth2/SAML المُهيأين.",
                "View Identity Providers",
                "عرض موفري الهوية",
                "SSO & Identity",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            new PermissionDefinition(
                "identity_providers",
                "create",
                "Add new OIDC, OAuth2 or SAML identity provider configurations.",
                "إضافة تكوينات موفر هوية OIDC أو OAuth2 أو SAML جديدة.",
                "Create Identity Provider",
                "إنشاء موفر هوية",
                "SSO & Identity",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            new PermissionDefinition(
                "identity_providers",
                "update",
                "Modify existing identity provider settings, credentials, and claim mappings.",
                "تعديل إعدادات موفر الهوية الحالية والبيانات الاعتمادية وتعيينات المطالبات.",
                "Update Identity Provider",
                "تعديل موفر الهوية",
                "SSO & Identity",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            new PermissionDefinition(
                "identity_providers",
                "delete",
                "Remove an identity provider configuration.",
                "إزالة تكوين موفر الهوية.",
                "Delete Identity Provider",
                "حذف موفر الهوية",
                "SSO & Identity",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            // ═══ OAUTH APPLICATIONS (4 permissions) ═══
            new PermissionDefinition(
                "oauth_apps",
                "view",
                "View registered OAuth2 client applications and their settings.",
                "عرض تطبيقات عميل OAuth2 المسجلة وإعداداتها.",
                "View OAuth Apps",
                "عرض تطبيقات OAuth",
                "SSO & Identity",
                RequiredFeature: "Identity.OAuthApps.Enabled"
            ),
            new PermissionDefinition(
                "oauth_apps",
                "create",
                "Register new OAuth2 client applications and generate credentials.",
                "تسجيل تطبيقات عميل OAuth2 جديدة وإنشاء بيانات الاعتماد.",
                "Create OAuth App",
                "إنشاء تطبيق OAuth",
                "SSO & Identity",
                RequiredFeature: "Identity.OAuthApps.Enabled"
            ),
            new PermissionDefinition(
                "oauth_apps",
                "update",
                "Modify OAuth2 application settings, redirect URIs and scopes.",
                "تعديل إعدادات تطبيق OAuth2 وعناوين URI للإعادة التوجيه والنطاقات.",
                "Update OAuth App",
                "تعديل تطبيق OAuth",
                "SSO & Identity",
                RequiredFeature: "Identity.OAuthApps.Enabled"
            ),
            new PermissionDefinition(
                "oauth_apps",
                "delete",
                "Delete an OAuth2 application and revoke all its issued tokens.",
                "حذف تطبيق OAuth2 وإبطال جميع الرموز المُصدَرة له.",
                "Delete OAuth App",
                "حذف تطبيق OAuth",
                "SSO & Identity",
                RequiredFeature: "Identity.OAuthApps.Enabled"
            ),
            // ═══ THEMES (4 permissions) ═══
            // Was dead code (commented out, and gated on "Customization.Themes.Enabled" --
            // a feature key that was never seeded anywhere; the real flag is
            // "Identity.ThemeMarketplace.Enabled" in IdentityFeatureProvider.cs). Left
            // permission checks in ThemesController ([PermissionRequired("themes.create")]
            // etc. on Create/Update/Delete/Deprecate/Duplicate/Reorder) permanently
            // unsatisfiable -- nobody, including platform admins, could ever pass them.
            // Re-enabled here with the corrected feature key. All four are PlatformOnly:
            // ThemeManagementView is explicitly a system-admin-only screen (route comment:
            // "/settings/themes (system admin only)") that curates the shared theme
            // marketplace catalog, not a tenant's own data -- tenants only browse/apply
            // themes (ThemesController's marketplace GET endpoints and POST .../apply,
            // gated on tenant_settings.update) which carry no themes.* permission check.
            new PermissionDefinition(
                "themes",
                "view",
                "View available UI themes and the active theme.",
                "عرض سمات واجهة المستخدم المتاحة والسمة النشطة.",
                "View Themes",
                "عرض السمات",
                "Customization",
                RequiredFeature: "Identity.ThemeMarketplace.Enabled",
                PlatformOnly: true
            ),
            new PermissionDefinition(
                "themes",
                "create",
                "Create and upload custom UI themes.",
                "إنشاء وتحميل سمات واجهة مستخدم مخصصة.",
                "Create Theme",
                "إنشاء سمة",
                "Customization",
                RequiredFeature: "Identity.ThemeMarketplace.Enabled",
                PlatformOnly: true
            ),
            new PermissionDefinition(
                "themes",
                "update",
                "Modify theme settings, color palettes, typography, and set the active theme.",
                "تعديل إعدادات السمة ولوحات الألوان والطباعة وتعيين السمة النشطة.",
                "Update Theme",
                "تعديل السمة",
                "Customization",
                RequiredFeature: "Identity.ThemeMarketplace.Enabled",
                PlatformOnly: true
            ),
            new PermissionDefinition(
                "themes",
                "delete",
                "Remove a custom theme from the theme library.",
                "إزالة سمة مخصصة من مكتبة السمات.",
                "Delete Theme",
                "حذف السمة",
                "Customization",
                RequiredFeature: "Identity.ThemeMarketplace.Enabled",
                PlatformOnly: true
            ),
        ];
}
