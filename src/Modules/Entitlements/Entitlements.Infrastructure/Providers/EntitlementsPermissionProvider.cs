// FILE-EXCEPTION: file length

using Core.Application.Abstractions.Seeding;

namespace Entitlements.Infrastructure.Providers;

/// <summary>
/// Entitlements module permission provider.
///
/// Owns all permissions for Feature/Edition/Bundle/Subscription/Billing/
/// Stripe Connect/Commissions/Revenue Analytics management.
/// Bridges into the IModulePermissionProvider DI pattern so the global
/// PermissionSeeder discovers them automatically at startup.
///
/// OWNED RESOURCES: features, editions, bundles, subscriptions, invoices,
///   transactions, billing, tenant_plans, customer_account_subscriptions,
///   tenant_feature_definitions, tenant_plan_promotions, stripe_connect,
///   tenant_stripe_connect, commissions, revenue_analytics,
///   tenant_payment_gateways, platform_stripe, payment_gateways
///
/// PlatformOnly: most of this module manages data across ALL tenants (the
/// platform's own billing dashboard, every tenant's subscriptions, the
/// platform's Stripe Connect/commission/CRM data) — those permissions are
/// marked PlatformOnly so they can never be auto-granted to a tenant's own
/// role via RequiredFeature matching, even when a tenant's edition happens to
/// enable the matching feature flag. Only the "tenant_*"-prefixed resources
/// (tenant_plans, customer_account_subscriptions, tenant_feature_definitions,
/// tenant_plan_promotions, tenant_stripe_connect, tenant_payment_gateways)
/// are genuine tenant self-service permissions over the tenant's own data.
/// </summary>
public sealed class EntitlementsPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Entitlements";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ═══ FEATURE MANAGEMENT (platform catalog) ═══
            new(
                "features",
                "view",
                "View the list of features and their basic information.",
                "عرض قائمة Features ومعلوماتهم الأساسية.",
                "View Features",
                "عرض Features",
                "Feature Management",
                "Entitlements",
                "Entitlements.Features.Enabled",
                PlatformOnly: true
            ),
            new(
                "features",
                "create",
                "Create new feature records.",
                "إنشاء سجلات Feature جديدة.",
                "Create Feature",
                "إنشاء Feature",
                "Feature Management",
                "Entitlements",
                "Entitlements.Features.Enabled",
                PlatformOnly: true
            ),
            new(
                "features",
                "update",
                "Modify existing feature details.",
                "تعديل تفاصيل Feature الحالي.",
                "Update Feature",
                "تعديل Feature",
                "Feature Management",
                "Entitlements",
                "Entitlements.Features.Enabled",
                PlatformOnly: true
            ),
            new(
                "features",
                "delete",
                "Delete a feature record (soft delete).",
                "حذف سجل Feature (حذف مؤقت).",
                "Delete Feature",
                "حذف Feature",
                "Feature Management",
                "Entitlements",
                "Entitlements.Features.Enabled",
                PlatformOnly: true
            ),
            new(
                "features",
                "override",
                "Set or remove per-tenant feature overrides (custom deals).",
                "تعيين أو إزالة تجاوزات الميزات لكل مستأجر (صفقات مخصصة).",
                "Override Features",
                "تجاوز الميزات",
                "Feature Management",
                "Entitlements",
                "Entitlements.TenantOverrides.Enabled",
                PlatformOnly: true
            ),
            new(
                "features",
                "resolve",
                "View resolved (effective) feature values for a tenant.",
                "عرض قيم الميزات الفعلية (المحسوبة) للمستأجر.",
                "Resolve Features",
                "حساب الميزات",
                "Feature Management",
                "Entitlements",
                "Entitlements.TenantOverrides.Enabled",
                PlatformOnly: true
            ),
            // ═══ EDITION MANAGEMENT (platform catalog) ═══
            new(
                "editions",
                "view",
                "View the list of editions and their feature configurations.",
                "عرض قائمة الإصدارات وتكويناتها.",
                "View Editions",
                "عرض الإصدارات",
                "Edition Management",
                "Entitlements",
                "Entitlements.Editions.Enabled",
                PlatformOnly: true
            ),
            new(
                "editions",
                "create",
                "Create new editions with feature bundles.",
                "إنشاء إصدارات جديدة مع حزم الميزات.",
                "Create Edition",
                "إنشاء إصدار",
                "Edition Management",
                "Entitlements",
                "Entitlements.Editions.Enabled",
                PlatformOnly: true
            ),
            new(
                "editions",
                "update",
                "Modify edition details and feature values.",
                "تعديل تفاصيل الإصدار وقيم الميزات.",
                "Update Edition",
                "تعديل إصدار",
                "Edition Management",
                "Entitlements",
                "Entitlements.Editions.Enabled",
                PlatformOnly: true
            ),
            new(
                "editions",
                "delete",
                "Delete an edition (soft delete).",
                "حذف إصدار (حذف مؤقت).",
                "Delete Edition",
                "حذف إصدار",
                "Edition Management",
                "Entitlements",
                "Entitlements.Editions.Enabled",
                PlatformOnly: true
            ),
            new(
                "editions",
                "assign",
                "Assign an edition to a tenant subscription.",
                "تعيين إصدار لاشتراك مستأجر.",
                "Assign Edition",
                "تعيين إصدار",
                "Edition Management",
                "Entitlements",
                "Entitlements.Subscriptions.Enabled",
                PlatformOnly: true
            ),
            // ═══ BUNDLE MANAGEMENT (platform catalog) ═══
            new(
                "bundles",
                "view",
                "View the list of permission bundles.",
                "عرض قائمة حزم الصلاحيات.",
                "View Bundles",
                "عرض الحزم",
                "Bundle Management",
                "Entitlements",
                "Entitlements.Editions.Enabled",
                PlatformOnly: true
            ),
            new(
                "bundles",
                "view_details",
                "View detailed permission and feature rules of a bundle.",
                "عرض قواعد الصلاحيات والميزات التفصيلية لحزمة.",
                "View Bundle Details",
                "عرض تفاصيل الحزمة",
                "Bundle Management",
                "Entitlements",
                "Entitlements.Editions.Enabled",
                PlatformOnly: true
            ),
            new(
                "bundles",
                "create",
                "Create a new permission bundle with grant/deny rules.",
                "إنشاء حزمة صلاحيات جديدة مع قواعد منح/رفض.",
                "Create Bundle",
                "إنشاء حزمة",
                "Bundle Management",
                "Entitlements",
                "Entitlements.Editions.Enabled",
                PlatformOnly: true
            ),
            new(
                "bundles",
                "update",
                "Modify an existing bundle's rules and settings.",
                "تعديل قواعد وإعدادات حزمة موجودة.",
                "Update Bundle",
                "تعديل الحزمة",
                "Bundle Management",
                "Entitlements",
                "Entitlements.Editions.Enabled",
                PlatformOnly: true
            ),
            new(
                "bundles",
                "delete",
                "Soft-delete a permission bundle.",
                "حذف حزمة الصلاحيات.",
                "Delete Bundle",
                "حذف الحزمة",
                "Bundle Management",
                "Entitlements",
                "Entitlements.Editions.Enabled",
                PlatformOnly: true
            ),
            // ═══ SUBSCRIPTION MANAGEMENT (platform-wide, across ALL tenants) ═══
            new(
                "subscriptions",
                "view",
                "View all tenant subscriptions, pricing, and MRR overview.",
                "عرض جميع اشتراكات المستأجرين والتسعير ونظرة عامة على الإيرادات الشهرية.",
                "View Subscriptions",
                "عرض الاشتراكات",
                "Subscription Management",
                "Entitlements",
                "Entitlements.Subscriptions.Enabled",
                PlatformOnly: true
            ),
            new(
                "subscriptions",
                "assign",
                "Assign, change, renew, suspend, or cancel tenant subscriptions.",
                "تعيين أو تغيير أو تجديد أو تعليق أو إلغاء اشتراكات المستأجرين.",
                "Manage Subscriptions",
                "إدارة الاشتراكات",
                "Subscription Management",
                "Entitlements",
                "Entitlements.Subscriptions.Enabled",
                PlatformOnly: true
            ),
            // ═══ BILLING MANAGEMENT (platform-wide) ═══
            new(
                "invoices",
                "view",
                "View invoices and billing history for tenants.",
                "عرض الفواتير وسجل الفوترة للمستأجرين.",
                "View Invoices",
                "عرض الفواتير",
                "Billing Management",
                "Entitlements",
                "Entitlements.Billing.Enabled",
                PlatformOnly: true
            ),
            new(
                "invoices",
                "export",
                "Export invoices as PDF or CSV for accounting purposes.",
                "تصدير الفواتير بصيغة PDF أو CSV لأغراض المحاسبة.",
                "Export Invoices",
                "تصدير الفواتير",
                "Billing Management",
                "Entitlements",
                "Entitlements.Billing.Export.Enabled",
                PlatformOnly: true
            ),
            new(
                "invoices",
                "manage",
                "Download, send, or manage tenant invoices.",
                "تنزيل أو إرسال أو إدارة فواتير المستأجر.",
                "Manage Invoices",
                "إدارة الفواتير",
                "Billing Management",
                "Entitlements",
                "Entitlements.Billing.Enabled",
                PlatformOnly: true
            ),
            new(
                "transactions",
                "view",
                "View payment transaction history and gateway details.",
                "عرض سجل معاملات الدفع وتفاصيل بوابة الدفع.",
                "View Transactions",
                "عرض المعاملات المالية",
                "Billing Management",
                "Entitlements",
                "Entitlements.Billing.Enabled",
                PlatformOnly: true
            ),
            new(
                "billing",
                "manage",
                "Manage billing settings, generate payment links, and issue manual invoices.",
                "إدارة إعدادات الفوترة وإنشاء روابط الدفع وإصدار الفواتير اليدوية.",
                "Manage Billing",
                "إدارة الفوترة",
                "Billing Management",
                "Entitlements",
                "Entitlements.Billing.Enabled",
                PlatformOnly: true
            ),
            new(
                "payment_gateways",
                "manage",
                "View and manage payment gateway configurations and statuses.",
                "عرض وإدارة تكوينات وحالات بوابات الدفع.",
                "Manage Payment Gateways",
                "إدارة بوابات الدفع",
                "Billing Management",
                "Entitlements",
                "Entitlements.Billing.Enabled",
                PlatformOnly: true
            ),
            // ═══ TIER 2: TENANT PLAN MANAGEMENT (tenant self-service, own data) ═══
            new(
                "tenant_plans",
                "view",
                "View the plans a tenant has defined for their end-users.",
                "عرض الخطط التي حددها المستأجر لمستخدميه النهائيين.",
                "View Tenant Plans",
                "عرض خطط المستأجر",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            new(
                "tenant_plans",
                "create",
                "Create new subscription plans for a tenant's end-users.",
                "إنشاء خطط اشتراك جديدة للمستخدمين النهائيين للمستأجر.",
                "Create Tenant Plan",
                "إنشاء خطة مستأجر",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            new(
                "tenant_plans",
                "update",
                "Modify or deactivate an existing tenant subscription plan.",
                "تعديل أو إلغاء تفعيل خطة اشتراك مستأجر موجودة.",
                "Update Tenant Plan",
                "تعديل خطة مستأجر",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            new(
                "tenant_plans",
                "delete",
                "Delete a tenant subscription plan (blocked if subscribers exist).",
                "حذف خطة اشتراك مستأجر (محظور إذا كان هناك مشتركون).",
                "Delete Tenant Plan",
                "حذف خطة مستأجر",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            // ═══ TIER 2: CUSTOMER ACCOUNT SUBSCRIPTION MANAGEMENT (tenant self-service, own data) ═══
            new(
                "customer_account_subscriptions",
                "view",
                "View the list of users subscribed to tenant plans.",
                "عرض قائمة المستخدمين المشتركين في خطط المستأجر.",
                "View Customer Account Subscriptions",
                "عرض اشتراكات المستخدمين",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.CustomerAccountSubscriptions.Enabled"
            ),
            new(
                "customer_account_subscriptions",
                "create",
                "Assign a user to a tenant subscription plan.",
                "تعيين مستخدم إلى خطة اشتراك مستأجر.",
                "Assign Customer Account Subscription",
                "تعيين اشتراك مستخدم",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.CustomerAccountSubscriptions.Enabled"
            ),
            new(
                "customer_account_subscriptions",
                "update",
                "Cancel or renew a user's subscription to a tenant plan.",
                "إلغاء أو تجديد اشتراك مستخدم في خطة مستأجر.",
                "Manage Customer Account Subscription",
                "إدارة اشتراك مستخدم",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.CustomerAccountSubscriptions.Enabled"
            ),
            new(
                "customer_account_subscriptions",
                "delete",
                "Hard-remove a customer account subscription record (use cancel for soft lifecycle management).",
                "حذف سجل اشتراك مستخدم بشكل دائم (استخدم الإلغاء لإدارة دورة الحياة).",
                "Delete Customer Account Subscription",
                "حذف اشتراك مستخدم",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.CustomerAccountSubscriptions.Enabled"
            ),
            // ═══ TIER 2: TENANT FEATURE DEFINITIONS (tenant self-service, own catalog) ═══
            new(
                "tenant_feature_definitions",
                "view",
                "View the feature definition catalog that tenants use to configure their plans.",
                "عرض كتالوج تعريفات الميزات الذي يستخدمه المستأجرون لتكوين خططهم.",
                "View Feature Definitions",
                "عرض تعريفات الميزات",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            new(
                "tenant_feature_definitions",
                "create",
                "Create new feature definitions in the tenant's feature catalog.",
                "إنشاء تعريفات ميزات جديدة في كتالوج ميزات المستأجر.",
                "Create Feature Definition",
                "إنشاء تعريف ميزة",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            new(
                "tenant_feature_definitions",
                "update",
                "Modify an existing feature definition in the tenant's catalog.",
                "تعديل تعريف ميزة موجود في كتالوج المستأجر.",
                "Update Feature Definition",
                "تعديل تعريف ميزة",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            new(
                "tenant_feature_definitions",
                "delete",
                "Delete a feature definition (blocked if assigned to active plans).",
                "حذف تعريف ميزة (محظور إذا كان مخصصاً لخطط نشطة).",
                "Delete Feature Definition",
                "حذف تعريف ميزة",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            // ═══ TIER 2: TENANT PLAN PROMOTIONS (tenant self-service, own promos) ═══
            new(
                "tenant_plan_promotions",
                "view",
                "View discount codes and promotional offers linked to tenant plans.",
                "عرض رموز الخصم والعروض الترويجية المرتبطة بخطط المستأجر.",
                "View Plan Promotions",
                "عرض عروض الخطة",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            new(
                "tenant_plan_promotions",
                "create",
                "Create new discount codes or promotional offers for tenant plans.",
                "إنشاء رموز خصم جديدة أو عروض ترويجية لخطط المستأجر.",
                "Create Plan Promotion",
                "إنشاء عرض خطة",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            new(
                "tenant_plan_promotions",
                "update",
                "Update existing promotional codes, discount values, or expiry dates.",
                "تحديث رموز الترويج الحالية أو قيم الخصم أو تواريخ الانتهاء.",
                "Update Plan Promotion",
                "تعديل عرض خطة",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            new(
                "tenant_plan_promotions",
                "delete",
                "Delete a promotional code from a tenant plan.",
                "حذف رمز ترويجي من خطة مستأجر.",
                "Delete Plan Promotion",
                "حذف عرض خطة",
                "Customer Account Subscription Management",
                "Entitlements",
                "Entitlements.TenantPlans.Enabled"
            ),
            // ═══ STRIPE CONNECT MANAGEMENT (platform managing OTHER tenants' Connect accounts) ═══
            new(
                "stripe_connect",
                "view",
                "View Stripe Connect accounts, onboarding status, and commission rates for tenants.",
                "عرض حسابات Stripe Connect وحالة التسجيل ومعدلات العمولة للمستأجرين.",
                "View Connect Accounts",
                "عرض حسابات Connect",
                "Stripe Connect",
                "Entitlements",
                "Entitlements.StripeConnect.Enabled",
                PlatformOnly: true
            ),
            new(
                "stripe_connect",
                "create",
                "Create Stripe Connect Express accounts for tenants and initiate onboarding.",
                "إنشاء حسابات Stripe Connect Express للمستأجرين وبدء عملية التسجيل.",
                "Create Connect Account",
                "إنشاء حساب Connect",
                "Stripe Connect",
                "Entitlements",
                "Entitlements.StripeConnect.Enabled",
                PlatformOnly: true
            ),
            new(
                "stripe_connect",
                "update",
                "Update Connect account settings, commission rates, and refresh onboarding links.",
                "تحديث إعدادات حساب Connect ومعدلات العمولة وتحديث روابط التسجيل.",
                "Update Connect Account",
                "تعديل حساب Connect",
                "Stripe Connect",
                "Entitlements",
                "Entitlements.StripeConnect.Enabled",
                PlatformOnly: true
            ),
            new(
                "stripe_connect",
                "delete",
                "Deactivate or remove a Stripe Connect account from a tenant.",
                "إلغاء تفعيل أو إزالة حساب Stripe Connect من مستأجر.",
                "Delete Connect Account",
                "حذف حساب Connect",
                "Stripe Connect",
                "Entitlements",
                "Entitlements.StripeConnect.Enabled",
                PlatformOnly: true
            ),
            // ═══ COMMISSION MANAGEMENT (platform-wide) ═══
            new(
                "commissions",
                "view",
                "View platform commission dashboard, trends, and per-tenant revenue analytics.",
                "عرض لوحة تحكم عمولات المنصة والاتجاهات وتحليلات الإيرادات لكل مستأجر.",
                "View Commissions",
                "عرض العمولات",
                "Commission Management",
                "Entitlements",
                "Entitlements.Commissions.Enabled",
                PlatformOnly: true
            ),
            new(
                "commissions",
                "export",
                "Export commission reports and financial data for accounting.",
                "تصدير تقارير العمولات والبيانات المالية للمحاسبة.",
                "Export Commissions",
                "تصدير العمولات",
                "Commission Management",
                "Entitlements",
                "Entitlements.Commissions.Enabled",
                PlatformOnly: true
            ),
            new(
                "commissions",
                "manage",
                "Retry failed commission invoice charges and manage payment collection.",
                "إعادة محاولة تحصيل فواتير العمولات الفاشلة وإدارة التحصيل.",
                "Manage Commissions",
                "إدارة العمولات",
                "Commission Management",
                "Entitlements",
                "Entitlements.Commissions.Enabled",
                PlatformOnly: true
            ),
            new(
                "commissions",
                "waive",
                "Waive commission invoices and write off outstanding commission balances.",
                "التنازل عن فواتير العمولات وشطب أرصدة العمولات المستحقة.",
                "Waive Commissions",
                "التنازل عن العمولات",
                "Commission Management",
                "Entitlements",
                "Entitlements.Commissions.Enabled",
                PlatformOnly: true
            ),
            // ═══ TENANT STRIPE CONNECT SELF-SERVICE (tenant self-service, own account) ═══
            new(
                "tenant_stripe_connect",
                "view",
                "View own Stripe Connect account status and onboarding progress.",
                "عرض حالة حساب Stripe Connect الخاص وتقدم الإعداد.",
                "View Own Connect Account",
                "عرض حساب Connect الخاص",
                "Tenant Stripe Connect",
                "Entitlements",
                "Entitlements.TenantStripeConnect.Enabled"
            ),
            new(
                "tenant_stripe_connect",
                "manage",
                "Manage own Stripe Connect account: onboard, refresh onboarding link, and access the Express dashboard.",
                "إدارة حساب Stripe Connect الخاص: التسجيل وتحديث رابط الإعداد والوصول إلى لوحة تحكم Express.",
                "Manage Own Connect Account",
                "إدارة حساب Connect الخاص",
                "Tenant Stripe Connect",
                "Entitlements",
                "Entitlements.TenantStripeConnect.Enabled"
            ),
            // ═══ REVENUE ANALYTICS (platform-wide) ═══
            new(
                "revenue_analytics",
                "view",
                "View revenue analytics: MRR movement, cohort retention, LTV, and forecast dashboards.",
                "عرض تحليلات الإيرادات: حركة الإيرادات الشهرية والاحتفاظ بالمجموعات والقيمة الدائمة ولوحات التوقعات.",
                "View Analytics",
                "عرض التحليلات",
                "Revenue Analytics",
                "Entitlements",
                "Entitlements.Analytics.Enabled",
                PlatformOnly: true
            ),
            new(
                "revenue_analytics",
                "view_health",
                "View tenant health scores, risk levels, and activity signals.",
                "عرض درجات صحة المستأجرين ومستويات المخاطر وإشارات النشاط.",
                "View Tenant Health",
                "عرض صحة المستأجرين",
                "Revenue Analytics",
                "Entitlements",
                "Entitlements.Analytics.Enabled",
                PlatformOnly: true
            ),
            new(
                "revenue_analytics",
                "manage_reports",
                "Configure scheduled analytics report preferences and export data.",
                "تكوين تفضيلات التقارير التحليلية المجدولة وتصدير البيانات.",
                "Manage Analytics Reports",
                "إدارة تقارير التحليلات",
                "Revenue Analytics",
                "Entitlements",
                "Entitlements.Analytics.Enabled",
                PlatformOnly: true
            ),
            new(
                "revenue_analytics",
                "export",
                "Export revenue analytics reports and raw data.",
                "تصدير تقارير تحليلات الإيرادات والبيانات الخام.",
                "Export Analytics",
                "تصدير التحليلات",
                "Revenue Analytics",
                "Entitlements",
                "Entitlements.Analytics.Enabled",
                PlatformOnly: true
            ),
            // ═══ TENANT PAYMENT GATEWAYS (self-service, tenant's own credentials) ═══
            new(
                "tenant_payment_gateways",
                "view",
                "View own payment gateway configurations and connection status.",
                "عرض تكوينات بوابات الدفع الخاصة وحالة الاتصال.",
                "View Payment Gateways",
                "عرض بوابات الدفع",
                "Tenant Payment Gateways",
                "Entitlements",
                "Entitlements.TenantGateways.Enabled"
            ),
            new(
                "tenant_payment_gateways",
                "configure",
                "Add or update payment gateway credentials (Stripe, PayPal, Paymob) for own tenant.",
                "إضافة أو تحديث بيانات اعتماد بوابة الدفع (Stripe, PayPal, Paymob) للمستأجر الخاص.",
                "Configure Gateway",
                "تكوين بوابة الدفع",
                "Tenant Payment Gateways",
                "Entitlements",
                "Entitlements.TenantGateways.Enabled"
            ),
            // NOTE: distinct from "configure" -- that action gates the real gateway
            // credentials endpoint (ConfigureGateway, a full upsert). This one exists
            // because Custom Fields' generic value-write gate hard-checks
            // "{permissionResource}.update" for every registered entity type
            // (SaveEntityCustomFieldValuesCommandHandler, design doc D5) -- without it,
            // custom field values on a tenant's own payment gateway record could never
            // be saved by anyone, since "update" was never a seeded action for this
            // resource. Does not affect gateway credentials.
            new(
                "tenant_payment_gateways",
                "update",
                "Update custom field values recorded against a tenant's own payment gateway (does not change gateway credentials -- use Configure for that).",
                "تحديث قيم الحقول المخصصة المسجلة على بوابة دفع المستأجر الخاصة (لا يغيّر بيانات اعتماد البوابة، استخدم صلاحية التكوين لذلك).",
                "Update Gateway Custom Fields",
                "تحديث الحقول المخصصة للبوابة",
                "Tenant Payment Gateways",
                "Entitlements",
                "Entitlements.TenantGateways.Enabled"
            ),
            new(
                "tenant_payment_gateways",
                "verify",
                "Test and verify payment gateway connection with live API calls.",
                "اختبار والتحقق من اتصال بوابة الدفع عبر استدعاءات API المباشرة.",
                "Verify Gateway",
                "التحقق من بوابة الدفع",
                "Tenant Payment Gateways",
                "Entitlements",
                "Entitlements.TenantGateways.Enabled"
            ),
            new(
                "tenant_payment_gateways",
                "remove",
                "Remove a configured payment gateway and its encrypted credentials from own tenant.",
                "إزالة بوابة دفع مكونة وبياناتها المشفرة من المستأجر الخاص.",
                "Remove Gateway",
                "إزالة بوابة الدفع",
                "Tenant Payment Gateways",
                "Entitlements",
                "Entitlements.TenantGateways.Enabled"
            ),
            // ═══ PLATFORM STRIPE DASHBOARD (platform-wide) ═══
            new(
                "platform_stripe",
                "view",
                "View the platform Stripe account dashboard (balances, transactions, payouts, and Connect summary).",
                "عرض لوحة تحكم حساب Stripe الخاص بالمنصة (الأرصدة والمعاملات والتحويلات وملخص Connect).",
                "View Platform Stripe Dashboard",
                "عرض لوحة تحكم Stripe للمنصة",
                "Platform Stripe",
                "Entitlements",
                "Entitlements.StripeConnect.Enabled",
                PlatformOnly: true
            ),
            // ═══ ONBOARDING ENGINE MANAGEMENT (platform's signup-wizard catalog) ═══
            new(
                "onboarding_questions",
                "view",
                "View the list of onboarding questions and their answer options.",
                "عرض قائمة أسئلة الإعداد وخيارات الإجابة الخاصة بها.",
                "View Onboarding Questions",
                "عرض أسئلة الإعداد",
                "Onboarding Engine",
                "Entitlements",
                "Entitlements.OnboardingEngine.Enabled",
                PlatformOnly: true
            ),
            new(
                "onboarding_questions",
                "create",
                "Create new onboarding questions with answer options.",
                "إنشاء أسئلة إعداد جديدة مع خيارات الإجابة.",
                "Create Onboarding Question",
                "إنشاء سؤال إعداد",
                "Onboarding Engine",
                "Entitlements",
                "Entitlements.OnboardingEngine.Enabled",
                PlatformOnly: true
            ),
            new(
                "onboarding_questions",
                "update",
                "Modify existing onboarding questions, labels, hints, and answer options.",
                "تعديل أسئلة الإعداد الحالية والتسميات والتلميحات وخيارات الإجابة.",
                "Update Onboarding Question",
                "تعديل سؤال إعداد",
                "Onboarding Engine",
                "Entitlements",
                "Entitlements.OnboardingEngine.Enabled",
                PlatformOnly: true
            ),
            new(
                "onboarding_questions",
                "delete",
                "Soft-delete an onboarding question (blocked for IsSystem questions).",
                "حذف سؤال إعداد (محظور للأسئلة النظامية).",
                "Delete Onboarding Question",
                "حذف سؤال إعداد",
                "Onboarding Engine",
                "Entitlements",
                "Entitlements.OnboardingEngine.Enabled",
                PlatformOnly: true
            ),
            new(
                "onboarding_rules",
                "view",
                "View the list of recommendation rules and their scoring conditions.",
                "عرض قائمة قواعد التوصية وشروط التسجيل الخاصة بها.",
                "View Recommendation Rules",
                "عرض قواعد التوصية",
                "Onboarding Engine",
                "Entitlements",
                "Entitlements.OnboardingEngine.Enabled",
                PlatformOnly: true
            ),
            new(
                "onboarding_rules",
                "create",
                "Create new recommendation rules with condition JSON and score bonuses.",
                "إنشاء قواعد توصية جديدة مع JSON الشروط ومكافآت الدرجات.",
                "Create Recommendation Rule",
                "إنشاء قاعدة توصية",
                "Onboarding Engine",
                "Entitlements",
                "Entitlements.OnboardingEngine.Enabled",
                PlatformOnly: true
            ),
            new(
                "onboarding_rules",
                "update",
                "Modify existing recommendation rules, conditions, scores, and reasons.",
                "تعديل قواعد التوصية الحالية والشروط والدرجات والأسباب.",
                "Update Recommendation Rule",
                "تعديل قاعدة توصية",
                "Onboarding Engine",
                "Entitlements",
                "Entitlements.OnboardingEngine.Enabled",
                PlatformOnly: true
            ),
            new(
                "onboarding_rules",
                "delete",
                "Soft-delete a recommendation rule (blocked for IsSystem rules).",
                "حذف قاعدة توصية (محظور للقواعد النظامية).",
                "Delete Recommendation Rule",
                "حذف قاعدة توصية",
                "Onboarding Engine",
                "Entitlements",
                "Entitlements.OnboardingEngine.Enabled",
                PlatformOnly: true
            ),
            // ═══ SIGNUP CONTENT MANAGEMENT (platform's own signup page content; unflagged global platform ops) ═══
            new(
                "signup_content",
                "view",
                "View the signup welcome screen content, trust marks, and customer logos.",
                "عرض محتوى شاشة الترحيب وعلامات الثقة وشعارات العملاء.",
                "View Signup Content",
                "عرض محتوى الاشتراك",
                "Signup Content",
                "Entitlements",
                null,
                PlatformOnly: true,
                IsGloballyAvailable: true
            ),
            new(
                "signup_content",
                "manage",
                "Edit welcome copy, trust marks, customer logos, and toggle live/seeded content mode.",
                "تحرير نصوص الترحيب وعلامات الثقة وشعارات العملاء وتبديل وضع المحتوى.",
                "Manage Signup Content",
                "إدارة محتوى الاشتراك",
                "Signup Content",
                "Entitlements",
                null,
                PlatformOnly: true,
                IsGloballyAvailable: true
            ),
        }.AsReadOnly();
}
