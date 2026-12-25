using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Providers;

/// <summary>
/// Core Identity module, admin management, user lifecycle, and RBAC feature declarations.
/// </summary>
public sealed partial class IdentityFeatureProvider : IModuleFeatureProvider
{
    private static IReadOnlyList<FeatureDefinition> GetCoreFeatures() =>
        [
            // ═══════════════════════════════════════════════════════════════
            //  IDENTITY MODULE — Admin Management
            // ═══════════════════════════════════════════════════════════════
            new(
                "Identity.Users.Enabled",
                "User Management",
                "إدارة المستخدمين",
                "Enable management of operational users",
                "تفعيل إدارة المستخدمين التشغيليين",
                "Boolean",
                "false",
                "Modules",
                100
            ),
            new(
                "Identity.Users.MaxPerTenant",
                "Max Users Per Tenant",
                "الحد الأقصى للمستخدمين لكل مستأجر",
                "Maximum operational users per tenant (-1 = unlimited, 0 = none)",
                "الحد الأقصى للمستخدمين التشغيليين لكل مستأجر (-1 = بلا حد، 0 = لا مستخدمين)",
                "Numeric",
                "0",
                "Quotas",
                101
            ),
            new(
                "Identity.Users.Transfer.Enabled",
                "User Transfer",
                "نقل المستخدمين",
                "Allow transferring operational users between tenants",
                "السماح بنقل المستخدمين التشغيليين بين المستأجرين",
                "Boolean",
                "false",
                "Security",
                102
            ),
            new(
                "Identity.Users.ResetPassword.Enabled",
                "Password Reset",
                "إعادة تعيين كلمة المرور",
                "Allow super admins to reset operational users' passwords",
                "السماح لكبار المشرفين بإعادة تعيين كلمات مرور المستخدمين التشغيليين",
                "Boolean",
                "false",
                "Security",
                103
            ),
            new(
                "Identity.BulkProvisioning",
                "Bulk Admin and Customer Account Provisioning",
                "الإنشاء الجماعي للمشرفين والمستخدمين",
                "Allow controlled bulk spreadsheet import and onboarding of admins and customer accounts.",
                "السماح بالاستيراد الجماعي وتهيئة المشرفين وحسابات العملاء عبر الجداول.",
                "Boolean",
                "false",
                "Security",
                104
            ),
            // ── Customer Account Management ──
            new(
                "Identity.CustomerAccounts.Enabled",
                "Customer Account Management",
                "إدارة حسابات العملاء",
                "Manage customer accounts",
                null,
                "Boolean",
                "false",
                "Modules",
                110
            ),
            new(
                "Identity.CustomerAccounts.MaxPerTenant",
                "Customer Account Limit per Tenant",
                "الحد الأقصى لحسابات العملاء",
                "Maximum customer accounts per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                111
            ),
            new(
                "Identity.CustomerAccounts.Unlock.Enabled",
                "Unlock Customer Accounts",
                "إلغاء قفل حساب العميل",
                "Allow unlocking locked customer accounts",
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
        ];
}
