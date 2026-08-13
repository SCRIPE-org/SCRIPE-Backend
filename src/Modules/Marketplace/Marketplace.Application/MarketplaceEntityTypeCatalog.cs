using Core.Application.Abstractions;

namespace Marketplace.Application;

/// <summary>
/// Registers Marketplace's one entity type. Ships its own catalog per the pattern
/// CoreEntityTypeCatalog.cs documents for modules beyond the foundational three
/// (OrganizationCore/PartyKernel/Hrms).
/// </summary>
public sealed class MarketplaceEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("marketplace.developer-profile", "Marketplace", "Developer Profile", "ملف المطور", "developerprofiles");
    }
}
