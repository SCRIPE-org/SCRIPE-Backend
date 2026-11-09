using Core.Application.Abstractions;

namespace CRM.Application;

/// <summary>
/// Self-registers CRM module entity types with the centralized IEntityTypeRegistry at startup.
/// Registers keys: "crm.lead", "crm.account", "crm.contact", "crm.opportunity".
/// </summary>
public sealed class CrmEntityTypeCatalog : IEntityTypeCatalog
{
    /// <summary>
    /// Registers all CRM module entity types, localization metadata, and permission scopes with the central registry.
    /// </summary>
    /// <param name="registry">Centralized entity type registry.</param>
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("crm.lead", "CRM", "Lead", "العميل المحتمل", "crm.leads");
        registry.Register("crm.account", "CRM", "Account", "الحساب التجاري", "crm.accounts");
        registry.Register("crm.contact", "CRM", "Contact", "جهة الاتصال", "crm.contacts");
        registry.Register(
            "crm.opportunity",
            "CRM",
            "Opportunity",
            "الفرصة البيعية",
            "crm.opportunities"
        );
    }
}
