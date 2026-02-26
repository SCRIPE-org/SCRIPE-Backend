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
                "true",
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
                "-1",
                "Identity",
                "Maximum admins per tenant (-1 = unlimited)",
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
                "true",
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
                "true",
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
                "-1",
                "Identity",
                "Maximum users per tenant (-1 = unlimited)",
                "Max Users Per Tenant",
                "الحد الأقصى للمستخدمين",
                "Quotas",
                111
            ),
            F(
                "Identity.Users.Unlock.Enabled",
                FeatureValueType.Boolean,
                "true",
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
                "true",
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
                "-1",
                "Identity",
                "Maximum roles per tenant (-1 = unlimited)",
                "Max Roles Per Tenant",
                "الحد الأقصى للأدوار",
                "Quotas",
                121
            ),
            F(
                "Identity.Roles.Clone.Enabled",
                FeatureValueType.Boolean,
                "true",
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
                "true",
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
                "-1",
                "Identity",
                "Maximum user groups per tenant (-1 = unlimited)",
                "Max User Groups",
                "الحد الأقصى لمجموعات المستخدمين",
                "Quotas",
                131
            ),
            F(
                "Identity.UserGroups.Restrictions.Enabled",
                FeatureValueType.Boolean,
                "true",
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
                "true",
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
                "true",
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
                "true",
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
                "true",
                "Identity",
                "Allow login via external providers (Google, Microsoft, etc.)",
                "External Login",
                "تسجيل دخول خارجي",
                "Security",
                151
            ),
            // ── Audit ──
            F(
                "Identity.Audit.Enabled",
                FeatureValueType.Boolean,
                "true",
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
                "90",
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
                "true",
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
                "true",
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
                "true",
                "Identity",
                "Enable in-app notification system",
                "Notifications",
                "الإشعارات",
                "Modules",
                180
            ),
            F(
                "Identity.Notifications.MaxPerDay",
                FeatureValueType.Numeric,
                "-1",
                "Identity",
                "Maximum notifications per day per tenant (-1 = unlimited)",
                "Max Notifications/Day",
                "الحد الأقصى للإشعارات يومياً",
                "Quotas",
                181
            ),
            // ── Menu & Dashboard ──
            F(
                "Identity.MenuCustomization.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "Allow customizing navigation menu items",
                "Menu Customization",
                "تخصيص القوائم",
                "Modules",
                180
            ),
            F(
                "Identity.Dashboard.Enabled",
                FeatureValueType.Boolean,
                "true",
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
            // ═══════════════════════════════════════════════════════════════
            //  TENANCY MODULE
            //  Controllers: TenantsController
            // ═══════════════════════════════════════════════════════════════
            F(
                "Tenancy.Enabled",
                FeatureValueType.Boolean,
                "true",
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
                "-1",
                "Tenancy",
                "Maximum direct child tenants (-1 = unlimited)",
                "Max Direct Children",
                "الحد الأقصى للمستأجرين الفرعيين",
                "Quotas",
                201
            ),
            F(
                "Tenancy.MaxDepth",
                FeatureValueType.Numeric,
                "3",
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
                "Tenancy.Settings.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Tenancy",
                "Allow tenants to configure their own settings",
                "Tenant Settings",
                "إعدادات المستأجر",
                "Modules",
                204
            ),
            F(
                "Tenancy.PermissionCustomize.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Tenancy",
                "Allow customizing permission pools for child tenants",
                "Permission Customization",
                "تخصيص الصلاحيات",
                "Security",
                205
            ),
            F(
                "Tenancy.Logo.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Tenancy",
                "Allow tenants to upload custom logos",
                "Tenant Logo",
                "شعار المستأجر",
                "Modules",
                206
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
                207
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
                208
            ),
            // ═══════════════════════════════════════════════════════════════
            //  COMMUNICATION MODULE
            //  Controllers: EmailsController, MessageTemplatesController,
            //               NotificationsController, WebhooksController
            // ═══════════════════════════════════════════════════════════════
            F(
                "Communication.Enabled",
                FeatureValueType.Boolean,
                "true",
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
                "true",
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
                "-1",
                "Communication",
                "Maximum email templates per tenant (-1 = unlimited)",
                "Max Templates",
                "الحد الأقصى للقوالب",
                "Quotas",
                302
            ),
            F(
                "Communication.ManualEmails.Enabled",
                FeatureValueType.Boolean,
                "true",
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
                "-1",
                "Communication",
                "Maximum manual emails per day per tenant (-1 = unlimited)",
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
                "true",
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
                "true",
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
                "-1",
                "Communication",
                "Maximum webhook subscriptions per tenant (-1 = unlimited)",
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
                "true",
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
                "1024",
                "Media",
                "Maximum storage per tenant in MB (-1 = unlimited)",
                "Max Storage (MB)",
                "الحد الأقصى للتخزين (ميجا)",
                "Quotas",
                401
            ),
            F(
                "Media.MaxFileSizeMB",
                FeatureValueType.Numeric,
                "50",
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
                "true",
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
                "true",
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
                "true",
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
                "true",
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
                "true",
                "Entitlements",
                "Enable subscription assignment to tenants",
                "Subscription Management",
                "إدارة الاشتراكات",
                "Modules",
                502
            ),
            F(
                "Entitlements.TenantOverrides.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Entitlements",
                "Enable per-tenant feature overrides beyond edition defaults",
                "Tenant Feature Overrides",
                "تجاوزات ميزات المستأجر",
                "Modules",
                503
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
