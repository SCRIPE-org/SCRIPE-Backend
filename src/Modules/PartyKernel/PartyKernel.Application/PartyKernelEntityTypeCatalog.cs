using Core.Application.Abstractions;

namespace PartyKernel.Application;

/// <summary>
/// Registers the PartyKernel canonical entity-type keys for audit logs, entity lookups, and custom fields.
/// </summary>
public sealed class PartyKernelEntityTypeCatalog : IEntityTypeCatalog
{
    /// <inheritdoc />
    public void Register(IEntityTypeRegistry registry)
    {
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
    }
}
