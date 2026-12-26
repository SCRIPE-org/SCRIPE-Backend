using Core.Application.Abstractions.Seeding;

namespace Marketplace.Infrastructure.Providers;

/// <summary>
/// Marketplace module permission provider.
///
/// Owns all RBAC permissions for the Marketplace module and supplies them
/// to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// Adding new entities: append PermissionDefinition entries here.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
///
/// OWNED RESOURCES:
///   applistings     → CRUD on app listings and categories
///   appsubmissions  → view / create / review submission workflow
///   developerprofiles → view / create / update / verify
///   appreviews      → view / create / delete reviews (+ update, custom-fields-only, see below)
///   apppurchases    → view / create purchase records
///   developerpayouts → view / process payout transfers
/// </summary>
public sealed class MarketplacePermissionProvider : IModulePermissionProvider
{
    /// <summary>Gets the module name used for permission grouping and seeding scope.</summary>
    public string ModuleName => "Marketplace";

    /// <summary>
    /// Returns the complete permission catalog for the Marketplace module.
    /// Covers: AppListings (CRUD), AppSubmissions (view/create/review),
    /// DeveloperProfiles (view/create/update/verify), AppReviews (view/create/delete),
    /// AppPurchases (view/create), DeveloperPayouts (view/process).
    /// </summary>
    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── App Listings ──────────────────────────────────────────────────────────────
            new(
                "applistings",
                "view",
                "View App Listings",
                "عرض التطبيقات",
                "View App Listings",
                "عرض التطبيقات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled"
            ),
            new(
                "applistings",
                "create",
                "Create App Listings",
                "إنشاء تطبيقات",
                "Create App Listings",
                "إنشاء تطبيقات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled"
            ),
            new(
                "applistings",
                "update",
                "Update App Listings",
                "تعديل تطبيقات",
                "Update App Listings",
                "تعديل تطبيقات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled"
            ),
            new(
                "applistings",
                "delete",
                "Delete App Listings",
                "حذف تطبيقات",
                "Delete App Listings",
                "حذف تطبيقات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled"
            ),
            // ── App Submissions ───────────────────────────────────────────────────────────
            new(
                "appsubmissions",
                "view",
                "View App Submissions",
                "عرض تقديمات التطبيقات",
                "View App Submissions",
                "عرض تقديمات التطبيقات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                RequiredAnyFeatures: ["Marketplace.Enabled", "Marketplace.SubmitApps"]
            ),
            new(
                "appsubmissions",
                "create",
                "Create App Submissions",
                "إنشاء تقديمات للتطبيقات",
                "Create App Submissions",
                "إنشاء تقديمات للتطبيقات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                RequiredAnyFeatures: ["Marketplace.Enabled", "Marketplace.SubmitApps"]
            ),
            new(
                "appsubmissions",
                "update",
                "Review App Submissions",
                "مراجعة تقديمات التطبيقات",
                "Review App Submissions",
                "مراجعة تقديمات التطبيقات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                RequiredAnyFeatures: ["Marketplace.Enabled", "Marketplace.SubmitApps"],
                PlatformOnly: true
            ),
            // ── Developer Profiles ────────────────────────────────────────────────────────
            new(
                "developerprofiles",
                "view",
                "View Developer Profiles",
                "عرض ملفات المطورين",
                "View Developer Profiles",
                "عرض ملفات المطورين",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                RequiredAnyFeatures: ["Marketplace.Enabled", "Marketplace.SubmitApps"]
            ),
            new(
                "developerprofiles",
                "create",
                "Register Developer",
                "تسجيل مطور",
                "Register Developer",
                "تسجيل مطور",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                RequiredAnyFeatures: ["Marketplace.Enabled", "Marketplace.SubmitApps"]
            ),
            new(
                "developerprofiles",
                "update",
                "Update Developer",
                "تحديث المطور",
                "Update Developer",
                "تحديث المطور",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                RequiredAnyFeatures: ["Marketplace.Enabled", "Marketplace.SubmitApps"]
            ),
            new(
                "developerprofiles",
                "verify",
                "Verify Developer",
                "توثيق المطور",
                "Verify Developer",
                "توثيق المطور",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                PlatformOnly: true
            ),
            // ── App Reviews ───────────────────────────────────────────────────────────────
            new(
                "appreviews",
                "view",
                "View Reviews",
                "عرض التقييمات",
                "View Reviews",
                "عرض التقييمات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                RequiredAnyFeatures: ["Marketplace.Enabled", "Marketplace.Reviews"]
            ),
            new(
                "appreviews",
                "create",
                "Create Review",
                "إضافة تقييم",
                "Create Review",
                "إضافة تقييم",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                RequiredAnyFeatures: ["Marketplace.Enabled", "Marketplace.Reviews"]
            ),
            new(
                "appreviews",
                "delete",
                "Delete Review",
                "حذف تقييم",
                "Delete Review",
                "حذف تقييم",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                RequiredAnyFeatures: ["Marketplace.Enabled", "Marketplace.Reviews"]
            ),
            // NOTE: appreviews has no real "update" action -- a review's own Rating/Title/
            // Content are immutable once posted (create/delete only, same shape as
            // compliance.dsr). This permission exists purely because Custom Fields' generic
            // value-write gate (SaveEntityCustomFieldValuesCommandHandler) hard-checks
            // "{permissionResource}.update" for every registered entity type -- without it,
            // custom field values on an app review could never be saved by anyone, since
            // "update" was never a seeded action for this resource. Same fix shape as
            // "tenant_payment_gateways.update". Does not grant edit rights over the review body.
            new(
                "appreviews",
                "update",
                "Update Review Custom Fields",
                "تحديث الحقول المخصصة للتقييم",
                "Update Review Custom Fields",
                "تحديث الحقول المخصصة للتقييم",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                RequiredAnyFeatures: ["Marketplace.Enabled", "Marketplace.Reviews"]
            ),
            // ── Financials ────────────────────────────────────────────────────────────────
            new(
                "apppurchases",
                "view",
                "View Purchases",
                "عرض المشتريات",
                "View Purchases",
                "عرض المشتريات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled"
            ),
            new(
                "apppurchases",
                "create",
                "Create Purchases",
                "إنشاء مشتريات",
                "Create Purchases",
                "إنشاء مشتريات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled"
            ),
            new(
                "developerpayouts",
                "view",
                "View Payouts",
                "عرض المدفوعات",
                "View Payouts",
                "عرض المدفوعات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled"
            ),
            new(
                "developerpayouts",
                "process",
                "Process Payouts",
                "معالجة المدفوعات",
                "Process Payouts",
                "معالجة المدفوعات",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                PlatformOnly: true
            ),
            new(
                "marketplacesettings",
                "manage",
                "Manage Marketplace Settings",
                "إدارة إعدادات السوق",
                "Manage Marketplace Settings",
                "إدارة إعدادات السوق",
                "Marketplace",
                "Marketplace",
                RequiredFeature: "Marketplace.Enabled",
                PlatformOnly: true
            ),
        }.AsReadOnly();
}
