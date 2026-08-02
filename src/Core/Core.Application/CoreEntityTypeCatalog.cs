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
        registry.Register("organization.legal-entity", "OrganizationCore", "Legal Entity", "الكيان القانوني");
        registry.Register("organization.business-unit", "OrganizationCore", "Business Unit", "وحدة الأعمال");
        registry.Register("organization.branch", "OrganizationCore", "Branch", "الفرع");
        registry.Register("organization.site", "OrganizationCore", "Site", "الموقع");
        registry.Register("organization.department", "OrganizationCore", "Department", "القسم");
        registry.Register("organization.team", "OrganizationCore", "Team", "الفريق");

        // ── Party & Relationship Kernel ────────────────────────────────
        registry.Register("party.party", "PartyKernel", "Party", "الطرف");
        registry.Register("party.person", "PartyKernel", "Party Person", "الشخص");
        registry.Register("party.organization", "PartyKernel", "Party Organization", "المؤسسة");
        registry.Register("party.role", "PartyKernel", "Party Role", "دور الطرف");
        registry.Register("party.relationship", "PartyKernel", "Party Relationship", "علاقة الطرف");
        registry.Register("party.contact-point", "PartyKernel", "Contact Point", "نقطة الاتصال");
        registry.Register("party.merge-candidate", "PartyKernel", "Merge Candidate", "مرشح الدمج");

        // ── HRMS Core ──────────────────────────────────────────────────
        registry.Register("hrms.staff-member", "Hrms", "Staff Member", "الموظف");
        registry.Register("hrms.employment-record", "Hrms", "Employment Record", "سجل التوظيف");
        registry.Register("hrms.staff-assignment", "Hrms", "Staff Assignment", "تكليف الموظف");
        registry.Register("hrms.staff-competency", "Hrms", "Staff Competency", "كفاءة الموظف");
        registry.Register("hrms.qualification", "Hrms", "Qualification", "المؤهل");
        registry.Register("hrms.certification", "Hrms", "Certification", "الشهادة");
        registry.Register("hrms.staff-availability", "Hrms", "Staff Availability", "توفر الموظف");
    }
}
