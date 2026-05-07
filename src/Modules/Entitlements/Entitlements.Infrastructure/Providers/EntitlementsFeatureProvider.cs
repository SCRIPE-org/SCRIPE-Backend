using Core.Application.Abstractions.Seeding;

namespace Entitlements.Infrastructure.Providers;

/// <summary>
/// Entitlements module feature provider.
///
/// Declares the entire platform feature catalog that controls what capabilities
/// tenants can access based on their subscription edition.
///
/// Discovered automatically by FeatureSeeder via IModuleFeatureProvider DI pattern.
/// Registered as Singleton in Entitlements.Infrastructure DependencyInjection.cs.
///
/// Features are organized by Module → Category → SortOrder:
///   Modules:    Identity, Tenancy, Communication, Media, Entitlements
///   Categories: Modules, Quotas, Security, Configuration
///
/// FeatureDefinition(Key, NameEn, NameAr, DescriptionEn?, DescriptionAr?, ValueType, DefaultValue, Category, SortOrder)
/// </summary>
public sealed class EntitlementsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Entitlements";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        // ═══════════════════════════════════════════════════════════════
        //  IDENTITY MODULE — Admin Management
        // ═══════════════════════════════════════════════════════════════
        new("Identity.Admins.Enabled", "Admin Management", "إدارة المشرفين",
            "Enable admin management sub-module", null, "Boolean", "false", "Modules", 100),

        new("Identity.Admins.MaxPerTenant", "Max Admins Per Tenant", "الحد الأقصى للمشرفين",
            "Maximum admins per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 101),

        new("Identity.Admins.Transfer.Enabled", "Admin Transfer", "نقل المشرفين",
            "Allow transferring admins between tenants", null, "Boolean", "false", "Security", 102),

        new("Identity.Admins.ResetPassword.Enabled", "Password Reset", "إعادة تعيين كلمة المرور",
            "Allow super admins to reset admin passwords", null, "Boolean", "false", "Security", 103),

        // ── User Management ──
        new("Identity.Users.Enabled", "User Management", "إدارة المستخدمين",
            "Enable user management sub-module", null, "Boolean", "false", "Modules", 110),

        new("Identity.Users.MaxPerTenant", "Max Users Per Tenant", "الحد الأقصى للمستخدمين",
            "Maximum users per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 111),

        new("Identity.Users.Unlock.Enabled", "User Unlock", "فتح حساب المستخدم",
            "Allow unlocking locked user accounts", null, "Boolean", "false", "Security", 112),

        // ── Role Management ──
        new("Identity.Roles.Enabled", "Role Management", "إدارة الأدوار",
            "Enable role management sub-module", null, "Boolean", "false", "Modules", 120),

        new("Identity.Roles.MaxPerTenant", "Max Roles Per Tenant", "الحد الأقصى للأدوار",
            "Maximum roles per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 121),

        new("Identity.Roles.Clone.Enabled", "Role Cloning", "استنساخ الأدوار",
            "Allow cloning roles with permissions", null, "Boolean", "false", "Modules", 122),

        // ── User Groups ──
        new("Identity.UserGroups.Enabled", "User Groups", "مجموعات المستخدمين",
            "Enable user groups sub-module", null, "Boolean", "false", "Modules", 130),

        new("Identity.UserGroups.MaxPerTenant", "Max User Groups", "الحد الأقصى لمجموعات المستخدمين",
            "Maximum user groups per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 131),

        new("Identity.UserGroups.Restrictions.Enabled", "Group Restrictions", "قيود المجموعات",
            "Allow setting restrictions on user groups", null, "Boolean", "false", "Security", 132),

        // ── Security ──
        new("Identity.Impersonation.Enabled", "Impersonation", "انتحال الصفة",
            "Allow admin impersonation capability", null, "Boolean", "false", "Security", 140),

        new("Identity.DrillDown.Enabled", "Drill-Down", "التصفح العميق للمستأجرين",
            "Allow drilling down into child tenant data", null, "Boolean", "false", "Security", 141),

        new("Identity.BulkOperations.Enabled", "Bulk Operations", "العمليات بالجملة",
            "Allow bulk activate/deactivate/delete operations", null, "Boolean", "false", "Modules", 142),

        new("Identity.CascadeDelete.Enabled", "Cascade Delete", "الحذف المتسلسل",
            "Allow cascade deletion of tenant and all descendants", null, "Boolean", "false", "Security", 143),

        new("Identity.Require2FA", "Require 2FA", "تفعيل المصادقة الثنائية",
            "Force two-factor authentication for all admins", null, "Boolean", "false", "Security", 144),

        new("Identity.PasswordPolicy.MinLength", "Min Password Length", "الحد الأدنى لطول كلمة المرور",
            "Minimum password length requirement", null, "Numeric", "8", "Security", 145),

        new("Identity.Login.MaxAttempts", "Max Login Attempts", "الحد الأقصى لمحاولات الدخول",
            "Maximum failed login attempts before lockout", null, "Numeric", "5", "Security", 146),

        new("Identity.Session.TimeoutMinutes", "Session Timeout (min)", "مهلة الجلسة (دقائق)",
            "Session timeout in minutes", null, "Numeric", "60", "Configuration", 147),

        new("Identity.Session.MaxConcurrent", "Max Concurrent Sessions", "الحد الأقصى للجلسات المتزامنة",
            "Maximum concurrent sessions per admin (-1 = unlimited)", null, "Numeric", "5", "Configuration", 148),

        new("Identity.SecurityPage.Enabled", "Security Page", "صفحة الأمان",
            "Enable security dashboard (login history, active sessions)", null, "Boolean", "false", "Modules", 149),

        new("Identity.2FA.Enabled", "Two-Factor Auth", "المصادقة الثنائية",
            "Enable two-factor authentication (TOTP enable/disable/confirm)", null, "Boolean", "false", "Security", 150),

        new("Identity.ExternalLogin.Enabled", "External Login", "تسجيل دخول خارجي",
            "Allow login via external providers (Google, Microsoft, etc.)", null, "Boolean", "false", "Security", 151),

        // ── Identity Providers (SSO / OIDC Client) ──
        new("Identity.IdentityProviders.Enabled", "Identity Providers (SSO)", "موفرو الهوية (SSO)",
            "Enable configuring external OIDC/SAML identity providers for SSO login", null, "Boolean", "false", "Modules", 152),

        new("Identity.IdentityProviders.MaxPerTenant", "Max Identity Providers", "الحد الأقصى لموفري الهوية",
            "Maximum identity providers per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 153),

        // ── OAuth Applications (OIDC Server) ──
        new("Identity.OAuthApps.Enabled", "OAuth Applications", "تطبيقات OAuth",
            "Enable registering OAuth/OIDC client applications that authenticate via NEXORA", null, "Boolean", "false", "Modules", 154),

        new("Identity.OAuthApps.MaxPerTenant", "Max OAuth Apps", "الحد الأقصى لتطبيقات OAuth",
            "Maximum OAuth applications per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 155),

        // ── Audit ──
        new("Identity.Audit.Enabled", "Audit Logs", "سجلات التدقيق",
            "Enable audit logging sub-module", null, "Boolean", "false", "Modules", 160),

        new("Identity.Audit.RetentionDays", "Audit Retention (days)", "مدة الاحتفاظ بسجلات التدقيق",
            "Days to retain audit logs before cleanup", null, "Numeric", "0", "Configuration", 161),

        new("Identity.Audit.Export.Enabled", "Audit Export", "تصدير سجلات التدقيق",
            "Allow exporting audit logs as CSV/Excel/PDF", null, "Boolean", "false", "Modules", 162),

        // ── Recycle Bin ──
        new("Identity.RecycleBin.Enabled", "Recycle Bin", "سلة المحذوفات",
            "Enable recycle bin for soft-deleted entities", null, "Boolean", "false", "Modules", 170),

        // ── Notifications ──
        new("Identity.Notifications.Enabled", "Notifications", "الإشعارات",
            "Enable in-app notification system", null, "Boolean", "false", "Modules", 182),

        new("Identity.Notifications.MaxPerDay", "Max Notifications/Day", "الحد الأقصى للإشعارات يومياً",
            "Maximum notifications per day per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 183),

        // ── Menu & Dashboard ──
        new("Identity.MenuCustomization.Enabled", "Menu Customization", "تخصيص القوائم",
            "Allow customizing navigation menu items", null, "Boolean", "false", "Modules", 185),

        new("Identity.Dashboard.Enabled", "Dashboard", "لوحة المعلومات",
            "Enable dashboard with statistics and analytics", null, "Boolean", "false", "Modules", 190),

        new("Identity.Dashboard.ExportReports.Enabled", "Export Reports", "تصدير التقارير",
            "Allow exporting dashboard reports as PDF/Excel", null, "Boolean", "false", "Modules", 191),

        // ── Theme Marketplace ──
        new("Identity.ThemeMarketplace.Enabled", "Theme Marketplace", "سوق السمات",
            "Enable theme marketplace and theme bundle management", null, "Boolean", "false", "Modules", 195),

        // ── Dashboard Builder ──
        new("Identity.DashboardBuilder.Enabled", "Dashboard Builder", "منشئ لوحة المعلومات",
            "Enable full dashboard builder in Customizer Studio", null, "Boolean", "false", "Modules", 196),

        new("Identity.DashboardBuilder.MaxLayouts", "Max Dashboard Layouts", "الحد الأقصى لتخطيطات لوحة المعلومات",
            "Number of layout templates accessible (-1 = all, 0 = none)", null, "Numeric", "8", "Quotas", 197),

        new("Identity.DashboardBuilder.CustomColors.Enabled", "Custom Colors", "ألوان مخصصة",
            "Allow custom hex color pickers for primary, secondary, and background colors", null, "Boolean", "false", "Modules", 198),

        new("Identity.DashboardBuilder.Gradients.Enabled", "Gradient Backgrounds", "خلفيات متدرجة",
            "Allow gradient background mode with direction and theme selection", null, "Boolean", "false", "Modules", 199),

        new("Identity.DashboardBuilder.ComponentStyles.Enabled", "Component Styles", "أنماط المكونات",
            "Allow component style customization (tables, buttons, inputs, badges, modals)", null, "Boolean", "false", "Modules", 200),

        new("Identity.DashboardBuilder.HoverEffects.Enabled", "Hover Effects", "تأثيرات التمرير",
            "Allow hover effect type and intensity configuration", null, "Boolean", "false", "Modules", 201),

        new("Identity.DashboardBuilder.AdminOverride.Enabled", "Admin Override Control", "تحكم تجاوز المشرف",
            "Allow tenants to toggle AllowAdminThemeOverride for per-admin customization", null, "Boolean", "false", "Security", 202),

        new("Identity.DashboardBuilder.AdminOverride.PathControl", "Admin Override Paths", "مسارات تجاوز المشرف",
            "Allow fine-grained path-based whitelist for admin setting overrides", null, "Boolean", "false", "Security", 203),

        new("Identity.DashboardBuilder.Presets.Enabled", "Dashboard Presets", "قوالب لوحة المعلومات",
            "Access to dashboard preset gallery with 20+ curated presets", null, "Boolean", "false", "Modules", 204),

        new("Identity.DashboardBuilder.Presets.MaxSaved", "Max Saved Presets", "الحد الأقصى للقوالب المحفوظة",
            "Max custom presets a tenant can save (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 205),

        new("Identity.DashboardBuilder.ExportImport.Enabled", "Export/Import Config", "تصدير/استيراد الإعدادات",
            "Allow JSON export/import of dashboard configuration", null, "Boolean", "false", "Modules", 206),

        new("Identity.DashboardBuilder.LogoCustomization.Enabled", "Logo Customization", "تخصيص الشعار",
            "Allow logo type, animation, and size customization", null, "Boolean", "false", "Modules", 207),

        // ═══════════════════════════════════════════════════════════════
        //  TENANCY MODULE
        // ═══════════════════════════════════════════════════════════════
        new("Tenancy.Enabled", "Tenant Management", "إدارة المستأجرين",
            "Enable tenant management module", null, "Boolean", "false", "Modules", 300),

        new("Tenancy.MaxDirectChildren", "Max Direct Children", "الحد الأقصى للمستأجرين الفرعيين",
            "Maximum direct child tenants (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 301),

        new("Tenancy.MaxDepth", "Max Hierarchy Depth", "أقصى عمق للتسلسل الهرمي",
            "Maximum tenant hierarchy depth", null, "Numeric", "0", "Quotas", 302),

        new("Tenancy.RetailerEditions", "Retailer Editions", "إصدارات الموزعين",
            "Allow tenant to create retail editions for sub-tenants", null, "Boolean", "false", "Modules", 303),

        new("Tenancy.MaxRetailEditions", "Max Retail Editions", "الحد الأقصى لإصدارات التجزئة",
            "Maximum number of retail editions a tenant can create", null, "Numeric", "0", "Quotas", 304),

        new("Identity.AdminPoolMode", "Admin Pool Mode", "وضع تجمع المسؤولين",
            "Admin quota allocation mode: shared, separate, or per_child", null, "String", "per_child", "Configuration", 311),

        new("Identity.TotalAdminPool", "Total Admin Pool", "إجمالي تجمع المسؤولين",
            "Total admin pool shared across the tenant hierarchy tree (-1 = unlimited)", null, "Numeric", "0", "Quotas", 306),

        new("Identity.TotalTenantPool", "Total Tenant Pool", "إجمالي تجمع المستأجرين",
            "Total tenant pool shared across the tenant hierarchy tree (-1 = unlimited)", null, "Numeric", "0", "Quotas", 307),

        new("Tenancy.Settings.Enabled", "Tenant Settings", "إعدادات المستأجر",
            "Allow tenants to configure their own settings", null, "Boolean", "false", "Modules", 308),

        new("Tenancy.Management.Enabled", "Tenant Management Panel", "لوحة إدارة المستأجرين",
            "Allow tenant to view, create, and manage child tenants", null, "Boolean", "false", "Modules", 309),

        new("Tenancy.PermissionCustomize.Enabled", "Permission Customization", "تخصيص الصلاحيات",
            "Allow customizing permission pools for child tenants", null, "Boolean", "false", "Security", 310),

        new("Tenancy.Logo.Enabled", "Tenant Logo", "شعار المستأجر",
            "Allow tenants to upload custom logos", null, "Boolean", "false", "Modules", 312),

        new("Tenancy.Branding.Enabled", "Tenant Branding", "العلامة التجارية للمستأجر",
            "Allow full branding customization (colors, fonts, styles)", null, "Boolean", "false", "Modules", 313),

        // ═══════════════════════════════════════════════════════════════
        //  ENTITLEMENTS MODULE (self-owned features)
        // ═══════════════════════════════════════════════════════════════
        new("Entitlements.Features.Enabled", "Feature Management", "إدارة الميزات",
            "Enable feature catalog management", null, "Boolean", "false", "Modules", 400),

        new("Entitlements.Editions.Enabled", "Edition Management", "إدارة الإصدارات",
            "Enable editions with feature bundles", null, "Boolean", "false", "Modules", 401),

        new("Entitlements.Bundles.Enabled", "Bundle Management", "إدارة الحزم",
            "Enable permission bundle management", null, "Boolean", "false", "Modules", 402),

        new("Entitlements.Subscriptions.Enabled", "Subscription Management", "إدارة الاشتراكات",
            "Enable tenant subscription management", null, "Boolean", "false", "Modules", 403),

        new("Entitlements.Billing.Enabled", "Billing Management", "إدارة الفوترة",
            "Enable billing and invoice management", null, "Boolean", "false", "Modules", 404),

        new("Entitlements.Billing.Export.Enabled", "Invoice Export", "تصدير الفواتير",
            "Allow exporting invoices as PDF or CSV", null, "Boolean", "false", "Modules", 405),

        new("Entitlements.TenantOverrides.Enabled", "Feature Overrides", "تجاوزات الميزات",
            "Allow per-tenant feature override (custom deals)", null, "Boolean", "false", "Modules", 406),

        new("Entitlements.TenantPlans.Enabled", "Tenant Plans", "خطط المستأجر",
            "Enable tenant subscription plan management", null, "Boolean", "false", "Modules", 407),

        new("Entitlements.UserSubscriptions.Enabled", "User Subscriptions", "اشتراكات المستخدمين",
            "Enable user subscription management for tenant plans", null, "Boolean", "false", "Modules", 408),

        new("Entitlements.StripeConnect.Enabled", "Stripe Connect", "Stripe Connect",
            "Enable Stripe Connect account management", null, "Boolean", "false", "Modules", 409),

        new("Entitlements.TenantStripeConnect.Enabled", "Tenant Stripe Connect", "Stripe Connect للمستأجر",
            "Enable tenant self-service Stripe Connect management", null, "Boolean", "false", "Modules", 410),

        new("Entitlements.Commissions.Enabled", "Commission Management", "إدارة العمولات",
            "Enable commission tracking and management", null, "Boolean", "false", "Modules", 411),

        new("Entitlements.Analytics.Enabled", "Revenue Analytics", "تحليلات الإيرادات",
            "Enable revenue analytics dashboards", null, "Boolean", "false", "Modules", 412),

        new("Entitlements.TenantGateways.Enabled", "Tenant Payment Gateways", "بوابات دفع المستأجر",
            "Enable tenant self-service payment gateway configuration", null, "Boolean", "false", "Modules", 413),

        // Entitlements self-owned top-level toggle
        new("Entitlements.Enabled", "Entitlements Module", "وحدة الاستحقاقات",
            "Enable entitlements management module", null, "Boolean", "false", "Modules", 414),

        // Tier-2 quotas
        new("Entitlements.TenantPlans.MaxPerTenant", "Max Tenant Plans", "الحد الأقصى لخطط المستأجر",
            "Maximum plans a tenant can create (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 415),

        new("Entitlements.UserSubscriptions.MaxPerTenant", "Max User Subscriptions", "الحد الأقصى لاشتراكات المستخدمين",
            "Maximum user subscriptions per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 416),

        // ═══════════════════════════════════════════════════════════════
        //  COMMUNICATION MODULE
        // ═══════════════════════════════════════════════════════════════
        new("Communication.Enabled", "Communication Module", "وحدة الاتصالات",
            "Enable communication module (emails, templates, webhooks)", null, "Boolean", "false", "Modules", 500),

        new("Communication.EmailTemplates.Enabled", "Email Templates", "قوالب البريد الإلكتروني",
            "Enable custom email/message template management", null, "Boolean", "false", "Modules", 501),

        new("Communication.EmailTemplates.MaxPerTenant", "Max Templates", "الحد الأقصى للقوالب",
            "Maximum email templates per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 502),

        new("Communication.ManualEmails.Enabled", "Manual Emails", "إرسال البريد اليدوي",
            "Allow sending manual emails to users/admins", null, "Boolean", "false", "Modules", 503),

        new("Communication.ManualEmails.MaxPerDay", "Max Emails/Day", "الحد الأقصى للبريد يومياً",
            "Maximum manual emails per day per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 504),

        new("Communication.BulkEmails.Enabled", "Bulk Emails", "البريد الجماعي",
            "Allow sending bulk emails to multiple recipients at once", null, "Boolean", "false", "Modules", 505),

        new("Communication.Notifications.Enabled", "Send Notifications", "إرسال الإشعارات",
            "Enable sending notifications from communication module", null, "Boolean", "false", "Modules", 506),

        new("Communication.Webhooks.Enabled", "Webhooks", "خطافات الويب",
            "Enable webhook subscription management", null, "Boolean", "false", "Modules", 510),

        new("Communication.Webhooks.MaxPerTenant", "Max Webhooks", "الحد الأقصى للخطافات",
            "Maximum webhook subscriptions per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 511),

        // ═══════════════════════════════════════════════════════════════
        //  MEDIA MODULE
        // ═══════════════════════════════════════════════════════════════
        new("Media.Enabled", "Media Module", "وحدة الوسائط",
            "Enable media/file upload module", null, "Boolean", "false", "Modules", 600),

        new("Media.MaxStorageMB", "Max Storage (MB)", "الحد الأقصى للتخزين (ميجا)",
            "Maximum storage per tenant in MB (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 601),

        new("Media.MaxFileSizeMB", "Max File Size (MB)", "الحد الأقصى لحجم الملف (ميجا)",
            "Maximum single file upload size in MB", null, "Numeric", "0", "Quotas", 602),

        new("Media.ImageProcessing.Enabled", "Image Processing", "معالجة الصور",
            "Enable image resizing and thumbnail generation", null, "Boolean", "false", "Modules", 603),

        new("Media.AllowedTypes", "Allowed File Types", "أنواع الملفات المسموحة",
            "Allowed MIME types for uploads (comma-separated)", null, "String", "image/*,application/pdf,text/*", "Configuration", 604),

        // ═══════════════════════════════════════════════════════════════
        //  TENANCY EXTENDED — Custom Domains
        // ═══════════════════════════════════════════════════════════════
        new("Tenancy.CustomDomain.Enabled", "Custom Domain", "نطاق مخصص",
            "Allow tenants to use custom domain names", null, "Boolean", "false", "Modules", 314),

        new("Tenancy.MaxCustomDomains", "Max Custom Domains", "الحد الأقصى للنطاقات المخصصة",
            "Maximum custom domains per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 315),

        // ═══════════════════════════════════════════════════════════════
        //  COMPLIANCE MODULE (full coverage)
        // ═══════════════════════════════════════════════════════════════
        new("Compliance.DataSubjectRequests.Enabled", "Data Subject Requests", "طلبات موضوع البيانات",
            "Enable GDPR/privacy data subject request (DSR) processing", null, "Boolean", "false", "Modules", 700),

        new("Compliance.DataRetention.Enabled", "Data Retention Policies", "سياسات الاحتفاظ بالبيانات",
            "Enable configuring and enforcing data retention policies", null, "Boolean", "false", "Modules", 701),

        new("Compliance.ConsentManagement.Enabled", "Consent Management", "إدارة الموافقة",
            "Enable tracking and managing user consent records", null, "Boolean", "false", "Modules", 702),

        new("Compliance.AuditTrail.Enabled", "Compliance Audit Trail", "مسار التدقيق للامتثال",
            "Enable compliance-grade immutable audit trail", null, "Boolean", "false", "Modules", 703),

        new("Compliance.Enabled", "Compliance Module", "وحدة الامتثال",
            "Enable the Compliance module — GDPR/CCPA/HIPAA data governance center", null, "Boolean", "false", "Modules", 704),

        new("Compliance.Dsr.Enabled", "Data Subject Requests (DSR)", "طلبات أصحاب البيانات",
            "Enable DSR management — GDPR right-to-access, erasure, portability", null, "Boolean", "false", "Modules", 710),

        new("Compliance.Dsr.MaxActivePerTenant", "Max Active DSRs", "الحد الأقصى لطلبات DSR النشطة",
            "Maximum concurrent active DSRs per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 711),

        new("Compliance.Dsr.SlaHours", "DSR SLA Hours", "ساعات معيار مستوى خدمة DSR",
            "SLA window in hours for DSR completion (default 720h = 30 days per GDPR Art. 12)", null, "Numeric", "720", "Configuration", 712),

        new("Compliance.Retention.Enabled", "Data Retention", "الاحتفاظ بالبيانات",
            "Enable data retention policy management — auto-anonymize or delete data after configured periods", null, "Boolean", "false", "Modules", 720),

        new("Compliance.DataInventory.Enabled", "Data Inventory", "مخزون البيانات",
            "Enable data inventory — categorize and document all personal data categories processed", null, "Boolean", "false", "Modules", 730),

        new("Compliance.Reports.Enabled", "Compliance Reports", "تقارير الامتثال",
            "Enable compliance reporting — generate and export regulatory audit reports", null, "Boolean", "false", "Modules", 740),

        new("Compliance.Reports.MaxPerMonth", "Max Monthly Reports", "الحد الأقصى للتقارير الشهرية",
            "Maximum compliance reports that can be generated per month (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 741),

        new("Compliance.Regulations.MaxPerTenant", "Max Regulation Profiles", "الحد الأقصى لملفات اللوائح",
            "Maximum regulation profiles a tenant can activate (-1 = unlimited)", null, "Numeric", "1", "Quotas", 750),

        new("Compliance.AutoDsrExecution.Enabled", "Auto DSR Execution", "تنفيذ DSR التلقائي",
            "Enable automatic DSR execution — approved erasure/export requests are processed by background job without manual trigger", null, "Boolean", "false", "Security", 760),

        new("Compliance.ConsentExpiry.Enabled", "Consent Expiry", "انتهاء صلاحية الموافقة",
            "Enable consent expiry — flag consent snapshots for re-consent when privacy policy version changes", null, "Boolean", "false", "Configuration", 770),
    ];
}
