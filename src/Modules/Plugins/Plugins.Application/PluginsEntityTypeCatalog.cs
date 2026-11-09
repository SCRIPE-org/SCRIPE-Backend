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
        // hasFrontendScreen: false — the Plugins frontend has a Definitions
        // screen (plugins.definition, wired) but no installed-plugins CRUD form.
        // Works over the values API today.
        registry.Register(
            "plugins.installation",
            "Plugins",
            "Plugin Installation",
            "تثبيت الإضافة",
            "plugins_installed",
            hasFrontendScreen: false
        );
        registry.Register(
            "plugins.definition",
            "Plugins",
            "Plugin Definition",
            "تعريف الإضافة",
            "plugins_definition"
        );
    }
}
