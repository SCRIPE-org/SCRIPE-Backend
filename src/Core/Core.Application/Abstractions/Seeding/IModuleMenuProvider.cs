namespace Core.Application.Abstractions.Seeding;

/// <summary>
/// Contract for modules to declare their own menu item definitions and workspace assignment.
/// The MenuItemSeeder discovers all implementations via DI and performs a smart-sync
/// (upsert by Slug + WorkspaceKey) on every startup.
///
/// Each provider owns a WorkspaceDefinition. Multiple providers sharing the same
/// WorkspaceDefinition.Key will all contribute items to that same workspace.
/// The WorkspaceSeeder de-duplicates by Key so registering "admin" twice is safe.
///
/// Usage:
///   services.AddSingleton&lt;IModuleMenuProvider, MyModuleMenuProvider&gt;();
/// </summary>
public interface IModuleMenuProvider
{
    /// <summary>
    /// The module name (e.g. "Identity", "Compliance", "CRM").
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// The workspace this module's menu items belong to.
    /// Providers sharing the same Key will all appear in the same workspace.
    /// Example: Identity, Compliance, and Entitlements all use Key = "admin".
    /// </summary>
    WorkspaceDefinition Workspace { get; }

    /// <summary>
    /// Returns the complete menu item tree for this module within its workspace.
    /// Children are nested using MenuItemDefinition.Children.
    /// All items are identified by a stable Slug (natural key) for smart-sync.
    /// </summary>
    IReadOnlyList<MenuItemDefinition> GetMenuItems();
}
