using Core.Infrastructure.Architecture;

namespace CRM.Infrastructure;

/// CRM module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
/// <summary>
/// Represents CRMModuleRegistration in the CRM module.
/// </summary>
internal class CRMModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("CRM", "/api/v1/crm", "1.0");
    }
}
