using Core.Application.Abstractions;

namespace OrganizationCore.Application;

/// <summary>
/// Registers the OrganizationCore canonical entity-type keys for audit logs, entity lookups, and WorkManagement links.
/// </summary>
public sealed class OrganizationCoreEntityTypeCatalog : IEntityTypeCatalog
{
    /// <inheritdoc />
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register(
            "organization.legal-entity",
            "OrganizationCore",
            "Legal Entity",
            "الكيان القانوني",
            "legal-entities",
            hasFrontendScreen: false
        );
        registry.Register(
            "organization.business-unit",
            "OrganizationCore",
            "Business Unit",
            "وحدة الأعمال",
            "business-units",
            hasFrontendScreen: false
        );
        registry.Register(
            "organization.branch",
            "OrganizationCore",
            "Branch",
            "الفرع",
            "branches",
            hasFrontendScreen: false
        );
        registry.Register(
            "organization.site",
            "OrganizationCore",
            "Site",
            "الموقع",
            "sites",
            hasFrontendScreen: false
        );
        registry.Register(
            "organization.department",
            "OrganizationCore",
            "Department",
            "القسم",
            "departments",
            hasFrontendScreen: false
        );
        registry.Register(
            "organization.team",
            "OrganizationCore",
            "Team",
            "الفريق",
            "teams",
            hasFrontendScreen: false
        );
    }
}
