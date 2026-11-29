using Core.Application.Abstractions;

namespace Compliance.Application;

/// <summary>
/// Registers Compliance's entity types. Ships its own catalog per the pattern
/// CoreEntityTypeCatalog.cs documents for modules beyond the foundational three
/// (OrganizationCore/PartyKernel/Hrms).
/// </summary>
public sealed class ComplianceEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register(
            "compliance.dsr",
            "Compliance",
            "Data Subject Request",
            "طلب صاحب البيانات",
            "compliance_dsr"
        );
        // hasFrontendScreen: false — Compliance's frontend covers DSR and Data
        // Inventory only; no retention-policy screen exists yet. Works over the
        // values API today.
        registry.Register(
            "compliance.retention-policy",
            "Compliance",
            "Retention Policy",
            "سياسة الاحتفاظ بالبيانات",
            "compliance_retention",
            hasFrontendScreen: false
        );
        registry.Register(
            "compliance.data-inventory",
            "Compliance",
            "Data Inventory",
            "مخزون البيانات",
            "compliance_data_inventory"
        );
    }
}
