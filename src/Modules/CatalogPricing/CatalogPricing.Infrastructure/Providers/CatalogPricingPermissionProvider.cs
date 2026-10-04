using Core.Application.Abstractions.Seeding;

namespace CatalogPricing.Infrastructure.Providers;

/// <summary>
/// CatalogPricing module permission provider.
///
/// Unlike the generic-CRUD shape <c>ResourceSchedulingBooking</c> shipped in Slice A/B (a recorded,
/// accepted drift from D-02 — see the Decision Register's 2026-08-07 changelog entry), CatalogPricing
/// and Finance use the proper Decision Register D-02 form:
/// <c>{module-kebab}.{capability}.{view|manage}</c>. There is no existing drift on this module to
/// stay consistent with, and the Journey Map and Architecture Map already write these capabilities
/// by name in this form — see the Decision Register's 2026-08-08 changelog entry.
///
/// The ten base capabilities and their action-class split come directly from Architecture Map
/// §10.1's <c>catalog-pricing.*</c> list. <c>calculate-quote</c> is <c>.view</c> per Journey 2's own
/// literal permission line (Product Journey and Experience Map, Journey 2: "catalog-pricing.
/// calculate-quote.view"). <c>validate-eligibility</c> and <c>view-commercials</c> are read-only
/// checks and are also <c>.view</c>; every other capability mutates state and is <c>.manage</c>.
/// <c>override-price</c> and <c>view-commercials</c> are this module's two sensitive capabilities
/// from Architecture Map §10.1's "sensitive capabilities requiring independent authorization" list
/// (the other four — override-conflict, approve-refund, override-closure, correct-attendance —
/// belong to ResourceSchedulingBooking/Finance/FacilityOperations, not this module).
///
/// This work package builds no commands/controllers yet (Domain + Infrastructure only — see the
/// work-package report). These permission rows are seeded ahead of the Application-layer work
/// package that will actually enforce them via <c>[PermissionRequired]</c>, the same way a
/// migration can ship before every consumer of a table exists.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
/// </summary>
public sealed class CatalogPricingPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "CatalogPricing";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            new(
                Resource: "catalog-pricing.create-catalog-item",
                Action: "manage",
                DescriptionEn: "Create new catalog items — the sellable things a tenant offers.",
                DescriptionAr: "إنشاء عناصر كتالوج جديدة — الأشياء القابلة للبيع التي يقدمها المستأجر.",
                NameEn: "Create Catalog Item",
                NameAr: "إنشاء عنصر الكتالوج",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.Enabled"
            ),
            new(
                Resource: "catalog-pricing.publish-offering",
                Action: "manage",
                DescriptionEn: "Publish an offering, making it purchasable.",
                DescriptionAr: "نشر عرض، مما يجعله قابلاً للشراء.",
                NameEn: "Publish Offering",
                NameAr: "نشر العرض",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.Enabled"
            ),
            new(
                Resource: "catalog-pricing.create-price-book-version",
                Action: "manage",
                DescriptionEn: "Create a new, effective-dated version of a price book.",
                DescriptionAr: "إنشاء إصدار جديد ساري المفعول من دفتر الأسعار.",
                NameEn: "Create Price Book Version",
                NameAr: "إنشاء إصدار دفتر الأسعار",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.Enabled"
            ),
            new(
                Resource: "catalog-pricing.set-price-rule",
                Action: "manage",
                DescriptionEn: "Create or modify a conditional pricing rule for an offering.",
                DescriptionAr: "إنشاء أو تعديل قاعدة تسعير شرطية لعرض ما.",
                NameEn: "Set Pricing Rule",
                NameAr: "تعيين قاعدة التسعير",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.DynamicRules.Enabled"
            ),
            new(
                Resource: "catalog-pricing.calculate-quote",
                Action: "view",
                DescriptionEn: "Calculate a price quote for a booking request.",
                DescriptionAr: "حساب عرض سعر لطلب حجز.",
                NameEn: "Calculate Quote",
                NameAr: "حساب عرض السعر",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.Enabled"
            ),
            new(
                Resource: "catalog-pricing.apply-contract-rate",
                Action: "manage",
                DescriptionEn: "Apply a negotiated customer agreement rate to a price calculation.",
                DescriptionAr: "تطبيق سعر اتفاقية عميل متفاوض عليه على حساب السعر.",
                NameEn: "Apply Contract Rate",
                NameAr: "تطبيق سعر العقد",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.Enabled"
            ),
            new(
                Resource: "catalog-pricing.validate-eligibility",
                Action: "view",
                DescriptionEn: "Check whether a customer or booking is eligible for a specific rate or discount.",
                DescriptionAr: "التحقق مما إذا كان العميل أو الحجز مؤهلاً لسعر أو خصم معين.",
                NameEn: "Validate Pricing Eligibility",
                NameAr: "التحقق من أهلية التسعير",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.Enabled"
            ),
            new(
                Resource: "catalog-pricing.apply-discount-tax",
                Action: "manage",
                DescriptionEn: "Apply a discount rule or tax category to a price calculation.",
                DescriptionAr: "تطبيق قاعدة خصم أو فئة ضريبية على حساب السعر.",
                NameEn: "Apply Discount or Tax",
                NameAr: "تطبيق خصم أو ضريبة",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.TaxesDiscounts.Enabled"
            ),
            new(
                Resource: "catalog-pricing.snapshot-price",
                Action: "manage",
                DescriptionEn: "Write the immutable price snapshot bound to a confirmed reservation.",
                DescriptionAr: "كتابة لقطة السعر الثابتة المرتبطة بحجز مؤكد.",
                NameEn: "Snapshot Price",
                NameAr: "تجميد لقطة السعر",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.Enabled"
            ),
            new(
                Resource: "catalog-pricing.retire-offering",
                Action: "manage",
                DescriptionEn: "Retire an offering, making it no longer purchasable.",
                DescriptionAr: "سحب عرض، مما يجعله غير قابل للشراء بعد الآن.",
                NameEn: "Retire Offering",
                NameAr: "سحب العرض",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.Enabled"
            ),

            // ── Sensitive capabilities (Architecture Map §10.1) — independent authorization,
            //    never folded into a broad "manage" (D-02). ──
            new(
                Resource: "catalog-pricing.override-price",
                Action: "manage",
                DescriptionEn: "Override a calculated price, bypassing normal pricing precedence. Sensitive — requires a recorded reason.",
                DescriptionAr: "تجاوز سعر محسوب، متجاوزًا أسبقية التسعير العادية. حساس — يتطلب سببًا مسجلاً.",
                NameEn: "Override Price",
                NameAr: "تجاوز السعر",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.DynamicRules.Enabled"
            ),
            new(
                Resource: "catalog-pricing.view-commercials",
                Action: "view",
                DescriptionEn: "View contract rates, margins, and other commercially sensitive pricing detail.",
                DescriptionAr: "عرض أسعار العقود والهوامش وتفاصيل التسعير الحساسة تجاريًا الأخرى.",
                NameEn: "View Commercial Terms",
                NameAr: "عرض الشروط التجارية",
                Category: "CatalogPricing Management",
                RequiredModule: "CatalogPricing",
                RequiredFeature: "CatalogPricing.Enabled"
            ),
        }.AsReadOnly();
}
