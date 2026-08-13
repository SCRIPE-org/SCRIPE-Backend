using Core.Application.Abstractions;

namespace Plugins.Application;

/// <summary>
/// Registers Plugins' one entity type. Ships its own catalog per the pattern
/// CoreEntityTypeCatalog.cs documents for modules beyond the foundational three
/// (OrganizationCore/PartyKernel/Hrms).
/// </summary>
public sealed class PluginsEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("plugins.installation", "Plugins", "Plugin Installation", "تثبيت الإضافة", "plugins_installed");
        registry.Register("plugins.definition", "Plugins", "Plugin Definition", "تعريف الإضافة", "plugins_definition");
    }
}
