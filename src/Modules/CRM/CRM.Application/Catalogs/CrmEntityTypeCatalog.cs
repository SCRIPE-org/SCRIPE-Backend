using Core.Application.Abstractions;

namespace CRM.Application.Catalogs;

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
        registry.Register(
            key: "crm.lead",
            owningModule: "CRM",
            displayNameEn: "Lead",
            displayNameAr: "العميل المحتمل",
            permissionResource: "crm.leads",
            hasFrontendScreen: true);

        registry.Register(
            key: "crm.account",
            owningModule: "CRM",
            displayNameEn: "Account",
            displayNameAr: "الحساب التجاري",
            permissionResource: "crm.accounts",
            hasFrontendScreen: true);

        registry.Register(
            key: "crm.contact",
            owningModule: "CRM",
            displayNameEn: "Contact",
            displayNameAr: "جهة الاتصال",
            permissionResource: "crm.contacts",
            hasFrontendScreen: true);

        registry.Register(
            key: "crm.opportunity",
            owningModule: "CRM",
            displayNameEn: "Opportunity",
            displayNameAr: "الفرصة البيعية",
            permissionResource: "crm.opportunities",
            hasFrontendScreen: true);
    }
}
