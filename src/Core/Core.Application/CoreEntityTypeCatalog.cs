using Core.Application.Abstractions;

namespace Core.Application;

/// <summary>
/// Declares the canonical, cross-module entity-type keys for the SCRIPE
/// foundation and the Phase 2A operating-model modules. Centralizing them here
/// keeps the keys stable and discoverable; audit logs, external references,
/// WorkManagement links, and Analytics events reference these instead of
/// hard-coded strings.
///
/// Keys follow "{module}.{entity}" in kebab-case. When a product module (2B+)
/// is added it should ship its own IEntityTypeCatalog rather than extending
/// this core catalog.
///
/// Implements <see cref="IEntityTypeCatalog"/> for auto-discovery at startup.
/// </summary>
internal sealed class CoreEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        // ── Organization Core ──────────────────────────────────────────
        // hasFrontendScreen: false — OrganizationCore has no frontend module at
        // all yet, so none of these six can render a Custom Fields section.
        // They are fully functional over the values API; flip each to the
        // default the day its screen ships.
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

        // ── Party & Relationship Kernel ────────────────────────────────
        registry.Register("party.party", "PartyKernel", "Party", "الطرف", "parties");
        registry.Register("party.person", "PartyKernel", "Party Person", "الشخص", "party-people");
        registry.Register(
            "party.organization",
            "PartyKernel",
            "Party Organization",
            "المؤسسة",
            "party-organizations"
        );
        registry.Register("party.role", "PartyKernel", "Party Role", "دور الطرف", "party-roles");
        registry.Register(
            "party.relationship",
            "PartyKernel",
            "Party Relationship",
            "علاقة الطرف",
            "party-relationships"
        );
        registry.Register(
            "party.contact-point",
            "PartyKernel",
            "Contact Point",
            "نقطة الاتصال",
            "contact-points"
        );
        registry.Register(
            "party.merge-candidate",
            "PartyKernel",
            "Merge Candidate",
            "مرشح الدمج",
            "merge-candidates"
        );

        // ── HRMS Core ──────────────────────────────────────────────────
        registry.Register("hrms.staff-member", "Hrms", "Staff Member", "الموظف", "staff-members");
        registry.Register(
            "hrms.employment-record",
            "Hrms",
            "Employment Record",
            "سجل التوظيف",
            "employment-records"
        );
        registry.Register(
            "hrms.staff-assignment",
            "Hrms",
            "Staff Assignment",
            "تكليف الموظف",
            "staff-assignments"
        );
        registry.Register(
            "hrms.staff-competency",
            "Hrms",
            "Staff Competency",
            "كفاءة الموظف",
            "staff-competencies"
        );
        registry.Register(
            "hrms.qualification",
            "Hrms",
            "Qualification",
            "المؤهل",
            "qualifications"
        );
        registry.Register(
            "hrms.certification",
            "Hrms",
            "Certification",
            "الشهادة",
            "certifications"
        );
        registry.Register(
            "hrms.staff-availability",
            "Hrms",
            "Staff Availability",
            "توفر الموظف",
            "staff-availabilities"
        );
    }
}
