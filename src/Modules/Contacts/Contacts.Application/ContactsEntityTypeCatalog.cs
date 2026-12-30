using Core.Application.Abstractions;

namespace Contacts.Application;

/// <summary>
/// Registers the Contacts canonical entity-type keys for audit logs, entity lookups, and custom fields.
/// </summary>
public sealed class ContactsEntityTypeCatalog : IEntityTypeCatalog
{
    /// <inheritdoc />
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("contacts.contact", "Contacts", "Contact", "جهة الاتصال", "contacts");
        registry.Register(
            "contacts.person",
            "Contacts",
            "Contact Person",
            "الشخص",
            "person-profiles"
        );
        registry.Register(
            "contacts.organization",
            "Contacts",
            "Contact Organization",
            "المؤسسة",
            "organization-profiles"
        );
        registry.Register(
            "contacts.role",
            "Contacts",
            "Contact Role",
            "دور جهة الاتصال",
            "contact-roles"
        );
        registry.Register(
            "contacts.relationship",
            "Contacts",
            "Contact Relationship",
            "علاقة جهة الاتصال",
            "contact-relationships"
        );
        registry.Register(
            "contacts.contact-point",
            "Contacts",
            "Contact Point",
            "نقطة الاتصال",
            "contact-points"
        );
        registry.Register(
            "contacts.merge-candidate",
            "Contacts",
            "Merge Candidate",
            "مرشح الدمج",
            "merge-candidates"
        );
    }
}
