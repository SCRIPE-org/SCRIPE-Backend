namespace Core.Application.Abstractions;

/// <summary>
/// VEN-01B. The canonical <c>QuotaCounter.ResourceType</c> values, shared by the module that
/// provisions counter rows (Entitlements) and the modules that reserve against them.
///
/// This exists because the two sides previously agreed by coincidence rather than by contract, and
/// the failure mode when they disagreed was silence: <c>TryReserveSlotAsync</c> treats a missing
/// counter row as "no quota regime provisioned" and grants the request, which is indistinguishable
/// from a tenant that genuinely has no limit. A booking module reserving against
/// <c>"Venue.MaxReservationsPerMonth"</c> while the provisioner emitted short lowercase types never
/// produced an error anywhere — it simply meant the fence was never closed.
///
/// Lives in Core rather than Entitlements because <see cref="IQuotaCounterService"/> does: consumer
/// modules must be able to name a resource type without taking a dependency on Entitlements, so the
/// system behaves identically when that module is not deployed.
///
/// These are persisted values. Never rename one without a data migration for the rows already
/// carrying it.
/// </summary>
public static class QuotaResourceTypes
{
    /// <summary>Confirmed reservations per billing period, plus in-flight holds — the <c>Venue.MaxReservationsPerMonth</c> entitlement.</summary>
    public const string Reservation = "reservation";

    /// <summary>Tenant administrators — the <c>Identity.Admins.MaxPerTenant</c> entitlement.</summary>
    public const string Admin = "admin";

    /// <summary>Tenant end-users — the <c>Identity.CustomerAccounts.MaxPerTenant</c> entitlement.</summary>
    public const string CustomerAccount = "customer_account";

    /// <summary>Tenant roles — the <c>Identity.Roles.MaxPerTenant</c> entitlement.</summary>
    public const string Role = "role";

    /// <summary>Direct child tenants — the <c>Tenancy.MaxDirectChildren</c> entitlement.</summary>
    public const string SubTenant = "subtenant";

    /// <summary>User groups — the <c>Identity.UserGroups.MaxPerTenant</c> entitlement.</summary>
    public const string UserGroup = "usergroup";

    /// <summary>Commercial CRM leads — the <c>CRM.MaxLeads</c> entitlement.</summary>
    public const string CrmLead = "crm_lead";

    /// <summary>Commercial CRM opportunities — the <c>CRM.MaxOpportunities</c> entitlement.</summary>
    public const string CrmOpportunity = "crm_opportunity";

    /// <summary>Canonical PartyKernel parties (Person and Organization shared pool) — the <c>PartyKernel.Parties.MaxPerTenant</c> entitlement.</summary>
    public const string Party = "party";

    /// <summary>Tenant API keys and personal access tokens — the <c>Integrations.ApiKeys.MaxPerTenant</c> entitlement.</summary>
    public const string ApiKey = "api_key";
}
