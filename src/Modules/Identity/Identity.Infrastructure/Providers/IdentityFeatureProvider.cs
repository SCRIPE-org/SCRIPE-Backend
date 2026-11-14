using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Providers;

/// <summary>
/// Identity module feature provider.
///
/// Declares all feature definitions that control what Identity and Tenancy
/// capabilities a tenant can access based on their subscription edition.
///
/// Discovered automatically by FeatureSeeder via IModuleFeatureProvider DI pattern.
/// Registered as Singleton in Identity.Infrastructure DependencyInjection.cs.
///
/// Features are organized by Module → Category → SortOrder:
///   Modules:    Identity, Tenancy
///   Categories: Modules, Quotas, Security, Configuration
///
/// FeatureDefinition(Key, NameEn, NameAr, DescriptionEn?, DescriptionAr?, ValueType, DefaultValue, Category, SortOrder)
/// </summary>
public sealed class IdentityFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Identity";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            // ═══════════════════════════════════════════════════════════════
            //  IDENTITY MODULE — Admin Management
            // ═══════════════════════════════════════════════════════════════
            new(
                "Identity.Admins.Enabled",
                "Admin Management",
                "إدارة المشرفين",
                "Enable admin management sub-module",
                null,
                "Boolean",
                "false",
                "Modules",
                100
            ),
            new(
                "Identity.Admins.MaxPerTenant",
                "Max Admins Per Tenant",
                "الحد الأقصى للمشرفين",
                "Maximum admins per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                101
            ),
            new(
                "Identity.Admins.Transfer.Enabled",
                "Admin Transfer",
                "نقل المشرفين",
                "Allow transferring admins between tenants",
                null,
                "Boolean",
                "false",
                "Security",
                102
            ),
            new(
                "Identity.Admins.ResetPassword.Enabled",
                "Password Reset",
                "إعادة تعيين كلمة المرور",
                "Allow super admins to reset admin passwords",
                null,
                "Boolean",
                "false",
                "Security",
                103
            ),
            new(
                "Identity.BulkProvisioning",
                "Bulk Admin & User Provisioning",
                "الإنشاء الجماعي للمشرفين والمستخدمين",
                "Allow controlled bulk spreadsheet import and onboarding of admins and users.",
                "السماح بالاستيراد الجماعي وتهيئة المشرفين والمستخدمين عبر الجداول.",
                "Boolean",
                "false",
                "Security",
                104
            ),
            // ── User Management ──
            new(
                "Identity.Users.Enabled",
                "User Management",
                "إدارة المستخدمين",
                "Enable user management sub-module",
                null,
                "Boolean",
                "false",
                "Modules",
                110
            ),
            new(
                "Identity.Users.MaxPerTenant",
                "Max Users Per Tenant",
                "الحد الأقصى للمستخدمين",
                "Maximum users per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                111
            ),
            new(
                "Identity.Users.Unlock.Enabled",
                "User Unlock",
                "فتح حساب المستخدم",
                "Allow unlocking locked user accounts",
                null,
                "Boolean",
                "false",
                "Security",
                112
            ),
            // ── Role Management ──
            new(
                "Identity.Roles.Enabled",
                "Role Management",
                "إدارة الأدوار",
                "Enable role management sub-module",
                null,
                "Boolean",
                "false",
                "Modules",
                120
            ),
            new(
                "Identity.Roles.MaxPerTenant",
                "Max Roles Per Tenant",
                "الحد الأقصى للأدوار",
                "Maximum roles per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                121
            ),
            new(
                "Identity.Roles.Clone.Enabled",
                "Role Cloning",
                "استنساخ الأدوار",
                "Allow cloning roles with permissions",
                null,
                "Boolean",
                "false",
                "Modules",
                122
            ),
            // ── User Groups ──
            new(
                "Identity.UserGroups.Enabled",
                "User Groups",
                "مجموعات المستخدمين",
                "Enable user groups sub-module",
                null,
                "Boolean",
                "false",
                "Modules",
                130
            ),
            new(
                "Identity.UserGroups.MaxPerTenant",
                "Max User Groups",
                "الحد الأقصى لمجموعات المستخدمين",
                "Maximum user groups per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                131
            ),
            new(
                "Identity.UserGroups.Restrictions.Enabled",
                "Group Restrictions",
                "قيود المجموعات",
                "Allow setting restrictions on user groups",
                null,
                "Boolean",
                "false",
                "Security",
                132
            ),
            // ── Security ──
            new(
                "Identity.Impersonation.Enabled",
                "Impersonation",
                "انتحال الصفة",
                "Allow admin impersonation capability",
                null,
                "Boolean",
                "false",
                "Security",
                140
            ),
            new(
                "Identity.DrillDown.Enabled",
                "Drill-Down",
                "التصفح العميق للمستأجرين",
                "Allow drilling down into child tenant data",
                null,
                "Boolean",
                "false",
                "Security",
                141
            ),
            new(
                "Identity.BulkOperations.Enabled",
                "Bulk Operations",
                "العمليات بالجملة",
                "Allow bulk activate/deactivate/delete operations",
                null,
                "Boolean",
                "false",
                "Modules",
                142
            ),
            new(
                "Identity.CascadeDelete.Enabled",
                "Cascade Delete",
                "الحذف المتسلسل",
                "Allow cascade deletion of tenant and all descendants",
                null,
                "Boolean",
                "false",
                "Security",
                143
            ),
            new(
                "Identity.Require2FA",
                "Require 2FA",
                "تفعيل المصادقة الثنائية",
                "Force two-factor authentication for all admins",
                null,
                "Boolean",
                "false",
                "Security",
                144
            ),
            new(
                "Identity.PasswordPolicy.MinLength",
                "Min Password Length",
                "الحد الأدنى لطول كلمة المرور",
                "Minimum password length requirement",
                null,
                "Numeric",
                "8",
                "Security",
                145
            ),
            new(
                "Identity.Login.MaxAttempts",
                "Max Login Attempts",
                "الحد الأقصى لمحاولات الدخول",
                "Maximum failed login attempts before lockout",
                null,
                "Numeric",
                "5",
                "Security",
                146
            ),
            new(
                "Identity.Session.TimeoutMinutes",
                "Session Timeout (min)",
                "مهلة الجلسة (دقائق)",
                "Session timeout in minutes",
                null,
                "Numeric",
                "60",
                "Configuration",
                147
            ),
            new(
                "Identity.Session.MaxConcurrent",
                "Max Concurrent Sessions",
                "الحد الأقصى للجلسات المتزامنة",
                "Maximum concurrent sessions per admin (-1 = unlimited)",
                null,
                "Numeric",
                "5",
                "Configuration",
                148
            ),
            new(
                "Identity.SecurityPage.Enabled",
                "Security Page",
                "صفحة الأمان",
                "Enable security dashboard (login history, active sessions)",
                null,
                "Boolean",
                "false",
                "Modules",
                149
            ),
            new(
                "Identity.VacationDelegation",
                "Vacation Delegation",
                "تفويض الإجازات",
                "Allow configuring vacation delegation for governance",
                null,
                "Boolean",
                "false",
                "Security",
                145
            ),
            new(
                "Identity.2FA.Enabled",
                "Two-Factor Auth",
                "المصادقة الثنائية",
                "Enable two-factor authentication (TOTP enable/disable/confirm)",
                null,
                "Boolean",
                "false",
                "Security",
                150
            ),
            new(
                "Identity.ExternalLogin.Enabled",
                "External Login",
                "تسجيل دخول خارجي",
                "Allow login via external providers (Google, Microsoft, etc.)",
                null,
                "Boolean",
                "false",
                "Security",
                151
            ),
            // ── Identity Providers (SSO / OIDC Client) ──
            new(
                "Identity.IdentityProviders.Enabled",
                "Identity Providers (SSO)",
                "موفرو الهوية (SSO)",
                "Enable configuring external OIDC/SAML identity providers for SSO login",
                null,
                "Boolean",
                "false",
                "Modules",
                152
            ),
            new(
                "Identity.IdentityProviders.MaxPerTenant",
                "Max Identity Providers",
                "الحد الأقصى لموفري الهوية",
                "Maximum identity providers per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                153
            ),
            // ── OAuth Applications (OIDC Server) ──
            new(
                "Identity.OAuthApps.Enabled",
                "OAuth Applications",
                "تطبيقات OAuth",
                "Enable registering OAuth/OIDC client applications that authenticate via SCRIPE",
                null,
                "Boolean",
                "false",
                "Modules",
                154
            ),
            new(
                "Identity.OAuthApps.MaxPerTenant",
                "Max OAuth Apps",
                "الحد الأقصى لتطبيقات OAuth",
                "Maximum OAuth applications per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                155
            ),
            // ── Audit ──
            new(
                "Identity.Audit.Enabled",
                "Audit Logs",
                "سجلات التدقيق",
                "Enable audit logging sub-module",
                null,
                "Boolean",
                "false",
                "Modules",
                160
            ),
            new(
                "Identity.Audit.RetentionDays",
                "Audit Retention (days)",
                "مدة الاحتفاظ بسجلات التدقيق",
                "Days to retain audit logs before cleanup",
                null,
                "Numeric",
                "0",
                "Configuration",
                161
            ),
            new(
                "Identity.Audit.Export.Enabled",
                "Audit Export",
                "تصدير سجلات التدقيق",
                "Allow exporting audit logs as CSV/Excel/PDF",
                null,
                "Boolean",
                "false",
                "Modules",
                162
            ),
            // ── Recycle Bin ──
            new(
                "Identity.RecycleBin.Enabled",
                "Recycle Bin",
                "سلة المحذوفات",
                "Enable recycle bin for soft-deleted entities",
                null,
                "Boolean",
                "false",
                "Modules",
                170
            ),
            // ── Notifications ──
            new(
                "Identity.Notifications.Enabled",
                "Notifications",
                "الإشعارات",
                "Enable in-app notification system",
                null,
                "Boolean",
                "false",
                "Modules",
                182
            ),
            new(
                "Identity.Notifications.MaxPerDay",
                "Max Notifications/Day",
                "الحد الأقصى للإشعارات يومياً",
                "Maximum notifications per day per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                183
            ),
            // ── Menu & Dashboard ──
            new(
                "Identity.MenuCustomization.Enabled",
                "Menu Customization",
                "تخصيص القوائم",
                "Allow customizing navigation menu items",
                null,
                "Boolean",
                "false",
                "Modules",
                185
            ),
            new(
                "Identity.Dashboard.Enabled",
                "Dashboard",
                "لوحة المعلومات",
                "Enable dashboard with statistics and analytics",
                null,
                "Boolean",
                "false",
                "Modules",
                190
            ),
            new(
                "Identity.Dashboard.ExportReports.Enabled",
                "Export Reports",
                "تصدير التقارير",
                "Allow exporting dashboard reports as PDF/Excel",
                null,
                "Boolean",
                "false",
                "Modules",
                191
            ),
            // ── Theme Marketplace ──
            new(
                "Identity.ThemeMarketplace.Enabled",
                "Theme Marketplace",
                "سوق السمات",
                "Enable theme marketplace and theme bundle management",
                null,
                "Boolean",
                "false",
                "Modules",
                195
            ),
            // ── Dashboard Builder ──
            new(
                "Identity.DashboardBuilder.Enabled",
                "Dashboard Builder",
                "منشئ لوحة المعلومات",
                "Enable full dashboard builder in Customizer Studio",
                null,
                "Boolean",
                "false",
                "Modules",
                196
            ),
            new(
                "Identity.DashboardBuilder.MaxLayouts",
                "Max Dashboard Layouts",
                "الحد الأقصى لتخطيطات لوحة المعلومات",
                "Number of layout templates accessible (-1 = all, 0 = none)",
                null,
                "Numeric",
                "8",
                "Quotas",
                197
            ),
            new(
                "Identity.DashboardBuilder.CustomColors.Enabled",
                "Custom Colors",
                "ألوان مخصصة",
                "Allow custom hex color pickers for primary, secondary, and background colors",
                null,
                "Boolean",
                "false",
                "Modules",
                198
            ),
            new(
                "Identity.DashboardBuilder.Gradients.Enabled",
                "Gradient Backgrounds",
                "خلفيات متدرجة",
                "Allow gradient background mode with direction and theme selection",
                null,
                "Boolean",
                "false",
                "Modules",
                199
            ),
            new(
                "Identity.DashboardBuilder.ComponentStyles.Enabled",
                "Component Styles",
                "أنماط المكونات",
                "Allow component style customization (tables, buttons, inputs, badges, modals)",
                null,
                "Boolean",
                "false",
                "Modules",
                200
            ),
            new(
                "Identity.DashboardBuilder.HoverEffects.Enabled",
                "Hover Effects",
                "تأثيرات التمرير",
                "Allow hover effect type and intensity configuration",
                null,
                "Boolean",
                "false",
                "Modules",
                201
            ),
            new(
                "Identity.DashboardBuilder.AdminOverride.Enabled",
                "Admin Override Control",
                "تحكم تجاوز المشرف",
                "Allow tenants to toggle AllowAdminThemeOverride for per-admin customization",
                null,
                "Boolean",
                "false",
                "Security",
                202
            ),
            new(
                "Identity.DashboardBuilder.AdminOverride.PathControl",
                "Admin Override Paths",
                "مسارات تجاوز المشرف",
                "Allow fine-grained path-based whitelist for admin setting overrides",
                null,
                "Boolean",
                "false",
                "Security",
                203
            ),
            new(
                "Identity.DashboardBuilder.Presets.Enabled",
                "Dashboard Presets",
                "قوالب لوحة المعلومات",
                "Access to dashboard preset gallery with 20+ curated presets",
                null,
                "Boolean",
                "false",
                "Modules",
                204
            ),
            new(
                "Identity.DashboardBuilder.Presets.MaxSaved",
                "Max Saved Presets",
                "الحد الأقصى للقوالب المحفوظة",
                "Max custom presets a tenant can save (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                205
            ),
            new(
                "Identity.DashboardBuilder.ExportImport.Enabled",
                "Export/Import Config",
                "تصدير/استيراد الإعدادات",
                "Allow JSON export/import of dashboard configuration",
                null,
                "Boolean",
                "false",
                "Modules",
                206
            ),
            new(
                "Identity.DashboardBuilder.LogoCustomization.Enabled",
                "Logo Customization",
                "تخصيص الشعار",
                "Allow logo type, animation, and size customization",
                null,
                "Boolean",
                "false",
                "Modules",
                207
            ),
            // ── Admin Pool (shared across Identity + Tenancy) ──
            new(
                "Identity.AdminPoolMode",
                "Admin Pool Mode",
                "وضع تجمع المسؤولين",
                "Admin quota allocation mode: shared, separate, or per_child",
                null,
                "String",
                "per_child",
                "Configuration",
                211
            ),
            new(
                "Identity.TotalAdminPool",
                "Total Admin Pool",
                "إجمالي تجمع المسؤولين",
                "Total admin pool shared across the tenant hierarchy tree (-1 = unlimited)",
                null,
                "Numeric",
                "0",
                "Quotas",
                306
            ),
            new(
                "Identity.TotalTenantPool",
                "Total Tenant Pool",
                "إجمالي تجمع المستأجرين",
                "Total tenant pool shared across the tenant hierarchy tree (-1 = unlimited)",
                null,
                "Numeric",
                "0",
                "Quotas",
                307
            ),
            // ═══════════════════════════════════════════════════════════════
            //  TENANCY MODULE
            // ═══════════════════════════════════════════════════════════════
            new(
                "Tenancy.Enabled",
                "Tenant Management",
                "إدارة المستأجرين",
                "Enable tenant management module",
                null,
                "Boolean",
                "false",
                "Modules",
                300
            ),
            new(
                "Tenancy.MaxDirectChildren",
                "Max Direct Children",
                "الحد الأقصى للمستأجرين الفرعيين",
                "Maximum direct child tenants (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                301
            ),
            new(
                "Tenancy.MaxDepth",
                "Max Hierarchy Depth",
                "أقصى عمق للتسلسل الهرمي",
                "Maximum tenant hierarchy depth",
                null,
                "Numeric",
                "0",
                "Quotas",
                302
            ),
            new(
                "Tenancy.RetailerEditions",
                "Retailer Editions",
                "إصدارات الموزعين",
                "Allow tenant to create retail editions for sub-tenants",
                null,
                "Boolean",
                "false",
                "Modules",
                303
            ),
            new(
                "Tenancy.MaxRetailEditions",
                "Max Retail Editions",
                "الحد الأقصى لإصدارات التجزئة",
                "Maximum number of retail editions a tenant can create",
                null,
                "Numeric",
                "0",
                "Quotas",
                304
            ),
            new(
                "Tenancy.Settings.Enabled",
                "Tenant Settings",
                "إعدادات المستأجر",
                "Allow tenants to configure their own settings",
                null,
                "Boolean",
                "false",
                "Modules",
                308
            ),
            new(
                "Tenancy.Management.Enabled",
                "Tenant Management Panel",
                "لوحة إدارة المستأجرين",
                "Allow tenant to view, create, and manage child tenants",
                null,
                "Boolean",
                "false",
                "Modules",
                309
            ),
            new(
                "Tenancy.PermissionCustomize.Enabled",
                "Permission Customization",
                "تخصيص الصلاحيات",
                "Allow customizing permission pools for child tenants",
                null,
                "Boolean",
                "false",
                "Security",
                310
            ),
            new(
                "Tenancy.Logo.Enabled",
                "Tenant Logo",
                "شعار المستأجر",
                "Allow tenants to upload custom logos",
                null,
                "Boolean",
                "false",
                "Modules",
                312
            ),
            new(
                "Tenancy.Branding.Enabled",
                "Tenant Branding",
                "العلامة التجارية للمستأجر",
                "Allow full branding customization (colors, fonts, styles)",
                null,
                "Boolean",
                "false",
                "Modules",
                313
            ),
            new(
                "Tenancy.CustomDomain.Enabled",
                "Custom Domain",
                "نطاق مخصص",
                "Allow tenants to use custom domain names",
                null,
                "Boolean",
                "false",
                "Modules",
                314
            ),
            new(
                "Tenancy.MaxCustomDomains",
                "Max Custom Domains",
                "الحد الأقصى للنطاقات المخصصة",
                "Maximum custom domains per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                315
            ),
        ];
}
