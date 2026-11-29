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
        registry.Register("crm.activity", "CRM", "Activity", "النشاط التجاري", "crm.activities");

        // Common plural and semantic aliases for compatibility
        registry.Register("crm.leads", "CRM", "Leads", "العملاء المحتملون", "crm.leads", false);
        registry.Register(
            "crm.accounts",
            "CRM",
            "Accounts",
            "الحسابات التجارية",
            "crm.accounts",
            false
        );
        registry.Register("crm.contacts", "CRM", "Contacts", "جهات الاتصال", "crm.contacts", false);
        registry.Register(
            "crm.opportunities",
            "CRM",
            "Opportunities",
            "الفرص البيعية",
            "crm.opportunities",
            false
        );
        registry.Register(
            "crm.activities",
            "CRM",
            "Activities",
            "الأنشطة التجارية",
            "crm.activities",
            false
        );
        registry.Register("crm.deal", "CRM", "Deal", "الصفقة", "crm.opportunities", false);
        registry.Register("crm.deals", "CRM", "Deals", "الصفقات", "crm.opportunities", false);
    }
}
