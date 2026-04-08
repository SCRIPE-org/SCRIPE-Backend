using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the initial Feature catalog on application startup.
/// Uses upsert logic — safe to run multiple times (idempotent).
///
/// Features are defined by the platform and represent controllable
/// capabilities/quotas that editions can configure.
///
/// Name = stable system key (e.g. "Identity.Admins.MaxPerTenant").
/// DisplayNameEn/Ar = user-facing labels for the UI.
///
/// ┌──────────────────────────────────────────────────────────────────┐
/// │  FEATURE CATALOG — organized by Module → Category → SortOrder   │
/// │                                                                  │
/// │  Modules:  Identity, Tenancy, Communication, Media, Entitlements │
/// │  Categories: Modules, Quotas, Security, Configuration            │
/// └──────────────────────────────────────────────────────────────────┘
/// </summary>
public static class FeatureSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("FeatureSeeder");
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();

        var features = GetFeatureDefinitions();
        var created = 0;

        foreach (var def in features)
        {
            var existing = await repo.GetByNameAsync(def.Name);
            if (existing != null)
                continue;

            await repo.AddAsync(
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = def.Name,
                    DisplayNameEn = def.DisplayNameEn,
                    DisplayNameAr = def.DisplayNameAr,
                    ValueType = def.ValueType,
                    DefaultValue = def.DefaultValue,
                    Module = def.Module,
                    Description = def.Description,
                    Category = def.Category,
                    SortOrder = def.SortOrder,
                    IsVisibleInUI = def.IsVisibleInUI,
                    IsSystem = true,
                    IsActive = true,
                }
            );

            created++;
        }

        if (created > 0)
        {
            await unitOfWork.SaveChangesAsync();
            logger.LogInformation(
                "FeatureSeeder: Created {Count} new features (total catalog: {Total})",
                created,
                features.Count
            );
        }
    }

    private static List<FeatureDef> GetFeatureDefinitions() =>
        [
            // ═══════════════════════════════════════════════════════════════
            //  IDENTITY MODULE
            //  Controllers: AdminsController, UsersController,
            //               RolesController, UserGroupsController,
            //               PermissionsController, AdminAuth, UserAuth
            //  System:      AuditController, RecycleBinController,
            //               DashboardController, MenusController
            // ═══════════════════════════════════════════════════════════════

            // ── Admin Management ──
            F(
                "Identity.Admins.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable admin management sub-module",
                "Admin Management",
                "إدارة المشرفين",
                "Modules",
                100
            ),
            F(
                "Identity.Admins.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Maximum admins per tenant (-1 = unlimited, 0 = none)",
                "Max Admins Per Tenant",
                "الحد الأقصى للمشرفين",
                "Quotas",
                101
            ),
            F(
                "Identity.Admins.Transfer.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow transferring admins between tenants",
                "Admin Transfer",
                "نقل المشرفين",
                "Security",
                102
            ),
            F(
                "Identity.Admins.ResetPassword.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow super admins to reset admin passwords",
                "Password Reset",
                "إعادة تعيين كلمة المرور",
                "Security",
                103
            ),
            // ── User Management ──
            F(
                "Identity.Users.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable user management sub-module",
                "User Management",
                "إدارة المستخدمين",
                "Modules",
                110
            ),
            F(
                "Identity.Users.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Maximum users per tenant (-1 = unlimited, 0 = none)",
                "Max Users Per Tenant",
                "الحد الأقصى للمستخدمين",
                "Quotas",
                111
            ),
            F(
                "Identity.Users.Unlock.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow unlocking locked user accounts",
                "User Unlock",
                "فتح حساب المستخدم",
                "Security",
                112
            ),
            // ── Role Management ──
            F(
                "Identity.Roles.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable role management sub-module",
                "Role Management",
                "إدارة الأدوار",
                "Modules",
                120
            ),
            F(
                "Identity.Roles.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Maximum roles per tenant (-1 = unlimited, 0 = none)",
                "Max Roles Per Tenant",
                "الحد الأقصى للأدوار",
                "Quotas",
                121
            ),
            F(
                "Identity.Roles.Clone.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow cloning roles with permissions",
                "Role Cloning",
                "استنساخ الأدوار",
                "Modules",
                122
            ),
            // ── User Groups ──
            F(
                "Identity.UserGroups.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable user groups sub-module",
                "User Groups",
                "مجموعات المستخدمين",
                "Modules",
                130
            ),
            F(
                "Identity.UserGroups.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Maximum user groups per tenant (-1 = unlimited, 0 = none)",
                "Max User Groups",
                "الحد الأقصى لمجموعات المستخدمين",
                "Quotas",
                131
            ),
            F(
                "Identity.UserGroups.Restrictions.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow setting restrictions on user groups",
                "Group Restrictions",
                "قيود المجموعات",
                "Security",
                132
            ),
            // ── Security Features ──
            F(
                "Identity.Impersonation.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow admin impersonation capability",
                "Impersonation",
                "انتحال الصفة",
                "Security",
                140
            ),
            F(
                "Identity.DrillDown.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow drilling down into child tenant data",
                "Drill-Down",
                "التصفح العميق للمستأجرين",
                "Security",
                141
            ),
            F(
                "Identity.BulkOperations.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow bulk activate/deactivate/delete operations",
                "Bulk Operations",
                "العمليات بالجملة",
                "Modules",
                142
            ),
            F(
                "Identity.CascadeDelete.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow cascade deletion of tenant and all descendants",
                "Cascade Delete",
                "الحذف المتسلسل",
                "Security",
                143
            ),
            F(
                "Identity.Require2FA",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Force two-factor authentication for all admins",
                "Require 2FA",
                "تفعيل المصادقة الثنائية",
                "Security",
                144
            ),
            F(
                "Identity.PasswordPolicy.MinLength",
                FeatureValueType.Numeric,
                "8",
                "Identity",
                "Minimum password length requirement",
                "Min Password Length",
                "الحد الأدنى لطول كلمة المرور",
                "Security",
                145
            ),
            F(
                "Identity.Login.MaxAttempts",
                FeatureValueType.Numeric,
                "5",
                "Identity",
                "Maximum failed login attempts before lockout",
                "Max Login Attempts",
                "الحد الأقصى لمحاولات الدخول",
                "Security",
                146
            ),
            F(
                "Identity.Session.TimeoutMinutes",
                FeatureValueType.Numeric,
                "60",
                "Identity",
                "Session timeout in minutes",
                "Session Timeout (min)",
                "مهلة الجلسة (دقائق)",
                "Configuration",
                147
            ),
            F(
                "Identity.Session.MaxConcurrent",
                FeatureValueType.Numeric,
                "5",
                "Identity",
                "Maximum concurrent sessions per admin (-1 = unlimited)",
                "Max Concurrent Sessions",
                "الحد الأقصى للجلسات المتزامنة",
                "Configuration",
                148
            ),
            F(
                "Identity.SecurityPage.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable security dashboard page (login history, active sessions)",
                "Security Page",
                "صفحة الأمان",
                "Modules",
                149
            ),
            F(
                "Identity.2FA.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable two-factor authentication (TOTP enable/disable/confirm)",
                "Two-Factor Auth",
                "المصادقة الثنائية",
                "Security",
                150
            ),
            F(
                "Identity.ExternalLogin.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow login via external providers (Google, Microsoft, etc.)",
                "External Login",
                "تسجيل دخول خارجي",
                "Security",
                151
            ),
            // ── Identity Providers (SSO / OIDC Client) ──
            F(
                "Identity.IdentityProviders.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable configuring external OIDC/SAML identity providers for SSO login",
                "Identity Providers (SSO)",
                "موفرو الهوية (SSO)",
                "Modules",
                152
            ),
            F(
                "Identity.IdentityProviders.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Maximum identity providers per tenant (-1 = unlimited, 0 = none)",
                "Max Identity Providers",
                "الحد الأقصى لموفري الهوية",
                "Quotas",
                153
            ),
            // ── OAuth Applications (OIDC Server) ──
            F(
                "Identity.OAuthApps.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable registering third-party OAuth/OIDC applications that authenticate via NEXORA",
                "OAuth Applications (OIDC Server)",
                "تطبيقات OAuth (خادم OIDC)",
                "Modules",
                154
            ),
            F(
                "Identity.OAuthApps.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Maximum OAuth applications per tenant (-1 = unlimited, 0 = none)",
                "Max OAuth Apps",
                "الحد الأقصى لتطبيقات OAuth",
                "Quotas",
                155
            ),
            // ── Audit ──
            F(
                "Identity.Audit.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable audit logging sub-module",
                "Audit Logs",
                "سجلات التدقيق",
                "Modules",
                160
            ),
            F(
                "Identity.Audit.RetentionDays",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Days to retain audit logs before cleanup",
                "Audit Retention Days",
                "مدة الاحتفاظ بسجلات التدقيق",
                "Configuration",
                161
            ),
            F(
                "Identity.Audit.Export.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow exporting audit logs as CSV/Excel/PDF",
                "Audit Export",
                "تصدير سجلات التدقيق",
                "Modules",
                162
            ),
            // ── RecycleBin ──
            F(
                "Identity.RecycleBin.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable recycle bin for soft-deleted entities",
                "Recycle Bin",
                "سلة المحذوفات",
                "Modules",
                170
            ),
            // ── Notifications ──
            F(
                "Identity.Notifications.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable in-app notification system",
                "Notifications",
                "الإشعارات",
                "Modules",
                182
            ),
            F(
                "Identity.Notifications.MaxPerDay",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Maximum notifications per day per tenant (-1 = unlimited, 0 = none)",
                "Max Notifications/Day",
                "الحد الأقصى للإشعارات يومياً",
                "Quotas",
                183
            ),
            // ── Menu & Dashboard ──
            F(
                "Identity.MenuCustomization.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow customizing navigation menu items",
                "Menu Customization",
                "تخصيص القوائم",
                "Modules",
                185
            ),
            F(
                "Identity.Dashboard.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable dashboard with statistics and analytics",
                "Dashboard",
                "لوحة المعلومات",
                "Modules",
                190
            ),
            F(
                "Identity.Dashboard.ExportReports.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow exporting dashboard reports as PDF/Excel",
                "Export Reports",
                "تصدير التقارير",
                "Modules",
                191
            ),
            // ── Theme Marketplace ──
            F(
                "Identity.ThemeMarketplace.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable theme marketplace and theme bundle management",
                "Theme Marketplace",
                "سوق السمات",
                "Modules",
                195
            ),
            // ── Dashboard Builder ──
            F(
                "Identity.DashboardBuilder.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Enable full dashboard builder in Customizer Studio (54+ settings across layouts, colors, components)",
                "Dashboard Builder",
                "منشئ لوحة المعلومات",
                "Modules",
                196
            ),
            F(
                "Identity.DashboardBuilder.MaxLayouts",
                FeatureValueType.Numeric,
                "8",
                "Identity",
                "Number of layout templates accessible (-1 = all 48, 0 = none)",
                "Max Dashboard Layouts",
                "الحد الأقصى لتخطيطات لوحة المعلومات",
                "Quotas",
                197
            ),
            F(
                "Identity.DashboardBuilder.CustomColors.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow custom hex color pickers for primary, secondary, and background colors",
                "Custom Colors",
                "ألوان مخصصة",
                "Modules",
                198
            ),
            F(
                "Identity.DashboardBuilder.Gradients.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow gradient background mode with direction and theme selection",
                "Gradient Backgrounds",
                "خلفيات متدرجة",
                "Modules",
                199
            ),
            F(
                "Identity.DashboardBuilder.ComponentStyles.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow component style customization (table, button, input, badge, modal, tooltip, etc.)",
                "Component Styles",
                "أنماط المكونات",
                "Modules",
                200
            ),
            F(
                "Identity.DashboardBuilder.HoverEffects.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow hover effect type and intensity configuration",
                "Hover Effects",
                "تأثيرات التمرير",
                "Modules",
                201
            ),
            F(
                "Identity.DashboardBuilder.AdminOverride.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow tenants to toggle AllowAdminThemeOverride for per-admin customization",
                "Admin Override Control",
                "تحكم تجاوز المشرف",
                "Security",
                202
            ),
            F(
                "Identity.DashboardBuilder.AdminOverride.PathControl",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow fine-grained path-based whitelist for admin setting overrides",
                "Admin Override Paths",
                "مسارات تجاوز المشرف",
                "Security",
                203
            ),
            F(
                "Identity.DashboardBuilder.Presets.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Access to dashboard preset gallery with 20+ curated presets",
                "Dashboard Presets",
                "قوالب لوحة المعلومات",
                "Modules",
                204
            ),
            F(
                "Identity.DashboardBuilder.Presets.MaxSaved",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Max custom presets a tenant can save (-1 = unlimited, 0 = none)",
                "Max Saved Presets",
                "الحد الأقصى للقوالب المحفوظة",
                "Quotas",
                205
            ),
            F(
                "Identity.DashboardBuilder.ExportImport.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow JSON export/import of dashboard configuration",
                "Export/Import Config",
                "تصدير/استيراد الإعدادات",
                "Modules",
                206
            ),
            F(
                "Identity.DashboardBuilder.LogoCustomization.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Allow logo type, animation, and size customization",
                "Logo Customization",
                "تخصيص الشعار",
                "Modules",
                207
            ),
            //  TENANCY MODULE
            //  Controllers: TenantsController
            // ═══════════════════════════════════════════════════════════════
            F(
                "Tenancy.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Tenancy",
                "Enable tenant management module",
                "Tenant Management",
                "إدارة المستأجرين",
                "Modules",
                200
            ),
            F(
                "Tenancy.MaxDirectChildren",
                FeatureValueType.Numeric,
                "0",
                "Tenancy",
                "Maximum direct child tenants (-1 = unlimited, 0 = none)",
                "Max Direct Children",
                "الحد الأقصى للمستأجرين الفرعيين",
                "Quotas",
                201
            ),
            F(
                "Tenancy.MaxDepth",
                FeatureValueType.Numeric,
                "0",
                "Tenancy",
                "Maximum tenant hierarchy depth",
                "Max Hierarchy Depth",
                "أقصى عمق للتسلسل الهرمي",
                "Quotas",
                202
            ),
            F(
                "Tenancy.RetailerEditions",
                FeatureValueType.Boolean,
                "false",
                "Tenancy",
                "Allow tenant to create retail editions for sub-tenants",
                "Retailer Editions",
                "إصدارات الموزعين",
                "Modules",
                203
            ),
            F(
                "Tenancy.MaxRetailEditions",
                FeatureValueType.Numeric,
                "0",
                "Tenancy",
                "Maximum number of retail editions a tenant can create",
                "Max Retail Editions",
                "الحد الأقصى لإصدارات التجزئة",
                "Quotas",
                204
            ),
            F(
                "Identity.AdminPoolMode",
                FeatureValueType.String,
                "per_child",
                "Identity",
                "Admin quota allocation mode: shared (parent+children share pool), separate (parent independent, children share pool), per_child (each child gets own limit)",
                "Admin Pool Mode",
                "وضع تجمع المسؤولين",
                "Configuration",
                211
            ),
            F(
                "Identity.TotalAdminPool",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Total admin pool shared across the tenant hierarchy tree (-1 = unlimited)",
                "Total Admin Pool",
                "إجمالي تجمع المسؤولين",
                "Quotas",
                206
            ),
            F(
                "Identity.TotalTenantPool",
                FeatureValueType.Numeric,
                "0",
                "Identity",
                "Total tenant pool shared across the tenant hierarchy tree (-1 = unlimited)",
                "Total Tenant Pool",
                "إجمالي تجمع المستأجرين",
                "Quotas",
                207
            ),
            F(
                "Tenancy.Settings.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Tenancy",
                "Allow tenants to configure their own settings",
                "Tenant Settings",
                "إعدادات المستأجر",
                "Modules",
                208
            ),
            F(
                "Tenancy.Management.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Tenancy",
                "Allow tenant to view, create, and manage child tenants",
                "Tenant Management",
                "إدارة المستأجرين الفرعيين",
                "Modules",
                209
            ),
            F(
                "Tenancy.PermissionCustomize.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Tenancy",
                "Allow customizing permission pools for child tenants",
                "Permission Customization",
                "تخصيص الصلاحيات",
                "Security",
                210
            ),
            F(
                "Tenancy.Logo.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Tenancy",
                "Allow tenants to upload custom logos",
                "Tenant Logo",
                "شعار المستأجر",
                "Modules",
                212
            ),
            F(
                "Tenancy.Branding.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Tenancy",
                "Allow tenants to customize branding (colors, fonts, themes)",
                "Custom Branding",
                "العلامة التجارية المخصصة",
                "Modules",
                213
            ),
            F(
                "Tenancy.CustomDomain.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Tenancy",
                "Allow tenants to use custom domain names",
                "Custom Domain",
                "نطاق مخصص",
                "Modules",
                214
            ),
            F(
                "Tenancy.MaxCustomDomains",
                FeatureValueType.Numeric,
                "0",
                "Tenancy",
                "Maximum custom domains per tenant (-1 = unlimited, 0 = none)",
                "Max Custom Domains",
                "الحد الأقصى للنطاقات المخصصة",
                "Quotas",
                215
            ),
            // ═══════════════════════════════════════════════════════════════
            //  COMMUNICATION MODULE
            //  Controllers: EmailsController, MessageTemplatesController,
            //               NotificationsController, WebhooksController
            // ═══════════════════════════════════════════════════════════════
            F(
                "Communication.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Communication",
                "Enable communication module (emails, templates, webhooks)",
                "Communication Module",
                "وحدة الاتصالات",
                "Modules",
                300
            ),
            F(
                "Communication.EmailTemplates.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Communication",
                "Enable custom email/message template management",
                "Email Templates",
                "قوالب البريد الإلكتروني",
                "Modules",
                301
            ),
            F(
                "Communication.EmailTemplates.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Communication",
                "Maximum email templates per tenant (-1 = unlimited, 0 = none)",
                "Max Templates",
                "الحد الأقصى للقوالب",
                "Quotas",
                302
            ),
            F(
                "Communication.ManualEmails.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Communication",
                "Allow sending manual emails to users/admins",
                "Manual Emails",
                "إرسال البريد اليدوي",
                "Modules",
                303
            ),
            F(
                "Communication.ManualEmails.MaxPerDay",
                FeatureValueType.Numeric,
                "0",
                "Communication",
                "Maximum manual emails per day per tenant (-1 = unlimited, 0 = none)",
                "Max Emails/Day",
                "الحد الأقصى للبريد يومياً",
                "Quotas",
                304
            ),
            F(
                "Communication.BulkEmails.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Communication",
                "Allow sending bulk emails to multiple recipients at once",
                "Bulk Emails",
                "البريد الجماعي",
                "Modules",
                305
            ),
            F(
                "Communication.Notifications.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Communication",
                "Enable sending notifications from communication module",
                "Send Notifications",
                "إرسال الإشعارات",
                "Modules",
                306
            ),
            F(
                "Communication.Webhooks.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Communication",
                "Enable webhook subscription management",
                "Webhooks",
                "خطافات الويب",
                "Modules",
                310
            ),
            F(
                "Communication.Webhooks.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Communication",
                "Maximum webhook subscriptions per tenant (-1 = unlimited, 0 = none)",
                "Max Webhooks",
                "الحد الأقصى للخطافات",
                "Quotas",
                311
            ),
            // ═══════════════════════════════════════════════════════════════
            //  MEDIA MODULE
            //  Controllers: UploadsController, DownloadsController,
            //               ImageUploadController
            // ═══════════════════════════════════════════════════════════════
            F(
                "Media.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Media",
                "Enable media/file upload module",
                "Media Module",
                "وحدة الوسائط",
                "Modules",
                400
            ),
            F(
                "Media.MaxStorageMB",
                FeatureValueType.Numeric,
                "0",
                "Media",
                "Maximum storage per tenant in MB (-1 = unlimited, 0 = none)",
                "Max Storage (MB)",
                "الحد الأقصى للتخزين (ميجا)",
                "Quotas",
                401
            ),
            F(
                "Media.MaxFileSizeMB",
                FeatureValueType.Numeric,
                "0",
                "Media",
                "Maximum single file upload size in MB",
                "Max File Size (MB)",
                "الحد الأقصى لحجم الملف (ميجا)",
                "Quotas",
                402
            ),
            F(
                "Media.ImageProcessing.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Media",
                "Enable image resizing and thumbnail generation",
                "Image Processing",
                "معالجة الصور",
                "Modules",
                403
            ),
            F(
                "Media.AllowedTypes",
                FeatureValueType.String,
                "image/*,application/pdf,text/*",
                "Media",
                "Allowed MIME types for uploads (comma-separated)",
                "Allowed File Types",
                "أنواع الملفات المسموحة",
                "Configuration",
                404
            ),
            // ═══════════════════════════════════════════════════════════════
            //  ENTITLEMENTS MODULE
            //  Controllers: EditionsController, FeaturesController,
            //               SubscriptionsController, TenantFeaturesController
            // ═══════════════════════════════════════════════════════════════
            F(
                "Entitlements.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Entitlements",
                "Enable entitlements management module",
                "Entitlements Module",
                "وحدة الاستحقاقات",
                "Modules",
                500
            ),
            F(
                "Entitlements.Editions.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Entitlements",
                "Enable edition management",
                "Edition Management",
                "إدارة الإصدارات",
                "Modules",
                501
            ),
            F(
                "Entitlements.Features.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Entitlements",
                "Enable feature catalog management (create/update/delete features)",
                "Feature Management",
                "إدارة الميزات",
                "Modules",
                502
            ),
            F(
                "Entitlements.Subscriptions.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Entitlements",
                "Enable subscription assignment to tenants",
                "Subscription Management",
                "إدارة الاشتراكات",
                "Modules",
                504
            ),
            F(
                "Entitlements.TenantOverrides.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Entitlements",
                "Enable per-tenant feature overrides beyond edition defaults",
                "Tenant Feature Overrides",
                "تجاوزات ميزات المستأجر",
                "Modules",
                503
            ),

            // ═══════════════════════════════════════════════════════════════
            //  ECOSYSTEM MODULE (Phase 4)
            //  Plugin Architecture, Integrations, Workflows, Reports, Bulk Ops
            // ═══════════════════════════════════════════════════════════════

            // ── Plugins ──
            F(
                "Ecosystem.Plugins.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Enable plugin marketplace and plugin installation",
                "Plugin Marketplace",
                "سوق الإضافات",
                "Modules",
                600
            ),
            F(
                "Ecosystem.Plugins.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Ecosystem",
                "Maximum installed plugins per tenant (-1 = unlimited, 0 = none)",
                "Max Plugins Per Tenant",
                "الحد الأقصى للإضافات",
                "Quotas",
                601
            ),
            F(
                "Ecosystem.Plugins.CustomDevelopment",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Allow tenants to develop and upload custom plugins",
                "Custom Plugin Development",
                "تطوير إضافات مخصصة",
                "Security",
                602
            ),

            // ── Integrations ──
            F(
                "Ecosystem.Integrations.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Enable third-party integration connections (Slack, Teams, etc.)",
                "Integration Framework",
                "إطار التكامل",
                "Modules",
                610
            ),
            F(
                "Ecosystem.Integrations.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Ecosystem",
                "Maximum integration connections per tenant (-1 = unlimited, 0 = none)",
                "Max Integrations",
                "الحد الأقصى للتكاملات",
                "Quotas",
                611
            ),
            F(
                "Ecosystem.Integrations.DirectorySync",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Enable directory sync with Azure AD / Google Workspace",
                "Directory Sync",
                "مزامنة الدليل",
                "Security",
                612
            ),

            // ── Templates ──
            F(
                "Ecosystem.Templates.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Enable project template gallery and scaffolding",
                "Template Gallery",
                "معرض القوالب",
                "Modules",
                620
            ),

            // ── Workflows ──
            F(
                "Ecosystem.Workflows.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Enable workflow/approval engine and visual builder",
                "Workflow Engine",
                "محرك مسارات العمل",
                "Modules",
                630
            ),
            F(
                "Ecosystem.Workflows.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Ecosystem",
                "Maximum workflow definitions per tenant (-1 = unlimited, 0 = none)",
                "Max Workflows",
                "الحد الأقصى لمسارات العمل",
                "Quotas",
                631
            ),
            F(
                "Ecosystem.Workflows.ParallelBranches",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Enable parallel branch and fork/join steps in workflows",
                "Parallel Branches",
                "الفروع المتوازية",
                "Modules",
                632
            ),

            // ── Reports ──
            F(
                "Ecosystem.Reports.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Enable report builder and BI engine",
                "Report Builder",
                "منشئ التقارير",
                "Modules",
                640
            ),
            F(
                "Ecosystem.Reports.MaxPerTenant",
                FeatureValueType.Numeric,
                "0",
                "Ecosystem",
                "Maximum saved reports per tenant (-1 = unlimited, 0 = none)",
                "Max Saved Reports",
                "الحد الأقصى للتقارير المحفوظة",
                "Quotas",
                641
            ),
            F(
                "Ecosystem.Reports.Scheduling",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Enable automated scheduled report execution via CRON",
                "Report Scheduling",
                "جدولة التقارير",
                "Modules",
                642
            ),

            // ── Bulk Operations ──
            F(
                "Ecosystem.BulkOperations.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Enable bulk import/export operations",
                "Bulk Operations",
                "العمليات المجمعة",
                "Modules",
                650
            ),
            F(
                "Ecosystem.BulkOperations.MaxFileSizeMb",
                FeatureValueType.Numeric,
                "10",
                "Ecosystem",
                "Maximum file size in MB for bulk import uploads (-1 = no limit)",
                "Max Upload Size (MB)",
                "الحد الأقصى لحجم الرفع (ميجابايت)",
                "Configuration",
                651
            ),

            // ── GraphQL API ──
            F(
                "Ecosystem.GraphQL.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Enable GraphQL API gateway for flexible queries",
                "GraphQL API",
                "واجهة GraphQL",
                "Modules",
                660
            ),
            F(
                "Ecosystem.GraphQL.MaxDepth",
                FeatureValueType.Numeric,
                "5",
                "Ecosystem",
                "Maximum query nesting depth to prevent abuse",
                "Max Query Depth",
                "الحد الأقصى لعمق الاستعلام",
                "Configuration",
                661
            ),
            F(
                "Ecosystem.GraphQL.IntrospectionEnabled",
                FeatureValueType.Boolean,
                "false",
                "Ecosystem",
                "Allow GraphQL schema introspection (disable in production)",
                "Schema Introspection",
                "فحص المخطط",
                "Security",
                662
            ),
        ];

    private static FeatureDef F(
        string name,
        FeatureValueType type,
        string defaultVal,
        string module,
        string desc,
        string displayNameEn,
        string displayNameAr,
        string category,
        int sortOrder,
        bool isVisibleInUI = true
    ) =>
        new(
            name,
            type,
            defaultVal,
            module,
            desc,
            displayNameEn,
            displayNameAr,
            category,
            sortOrder,
            isVisibleInUI
        );

    private sealed record FeatureDef(
        string Name,
        FeatureValueType ValueType,
        string DefaultValue,
        string Module,
        string Description,
        string DisplayNameEn,
        string DisplayNameAr,
        string Category,
        int SortOrder,
        bool IsVisibleInUI
    );
}
