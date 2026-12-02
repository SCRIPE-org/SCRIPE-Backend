using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Providers;

/// <summary>
/// Multi-tenancy hierarchy, custom domain, and retail edition feature declarations.
/// </summary>
public sealed partial class IdentityFeatureProvider : IModuleFeatureProvider
{
    private static IReadOnlyList<FeatureDefinition> GetTenancyFeatures() =>
        [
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
