using Core.Application.Abstractions;

namespace Marketplace.Application;

/// <summary>
/// Registers Marketplace's entity types. Ships its own catalog per the pattern
/// CoreEntityTypeCatalog.cs documents for modules beyond the foundational three
/// (OrganizationCore/PartyKernel/Hrms).
/// </summary>
public sealed class MarketplaceEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        // hasFrontendScreen: false — Marketplace's frontend covers categories
        // only; no developer-profile screen exists yet. Works over the values
        // API today.
        registry.Register(
            "marketplace.developer-profile",
            "Marketplace",
            "Developer Profile",
            "ملف المطور",
            "developerprofiles",
            hasFrontendScreen: false
        );

        // hasFrontendScreen: false — no app-listing create/edit form exists yet.
        // AppListing itself has no TenantId column (owned indirectly via
        // DeveloperProfileId -> DeveloperProfile.TenantId); registered anyway
        // per deliberate decision, accepting that custom-field values get
        // stamped with whoever's writing rather than the listing's own tenant.
        registry.Register(
            "marketplace.applisting",
            "Marketplace",
            "App Listing",
            "قائمة التطبيق",
            "applistings",
            hasFrontendScreen: false
        );

        // hasFrontendScreen: false — no app-review create/edit form exists yet.
        // AppReview carries its own non-null TenantId plus the reviewing
        // UserId, so it is tenant-scoped like DeveloperProfile.
        registry.Register(
            "marketplace.app-review",
            "Marketplace",
            "App Review",
            "تقييم التطبيق",
            "appreviews",
            hasFrontendScreen: false
        );
    }
}
