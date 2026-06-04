namespace Plugins.Application.Abstractions;

/// <summary>
/// Generates short-lived, signed JWTs scoped to a plugin installation context.
/// 
/// <para>
/// This service exists in the Plugins module (not Identity) to avoid a cross-module dependency.
/// It reads the same <c>Jwt</c> configuration section from <c>appsettings.json</c> so that tokens
/// are signed with the same key and can be validated by the global JWT middleware.
/// </para>
/// 
/// <para>
/// <b>Usage:</b> Tier 2 plugins exchange a long-lived API key for a short-lived JWT via the
/// <c>PluginAuthController.Exchange</c> endpoint. The returned token is scoped to:
/// <list type="bullet">
///   <item><c>sub</c> — plugin installation ID (unique identifier for this installed instance)</item>
///   <item><c>tenant_id</c> — the tenant that owns the installation</item>
///   <item><c>scope</c> — "plugin-api" (restricts access to plugin-scoped endpoints only)</item>
///   <item><c>plugin_id</c> — the plugin definition ID for audit trail</item>
/// </list>
/// </para>
/// </summary>
public interface IPluginTokenService
{
    /// <summary>
    /// Generates a signed JWT scoped to a specific plugin installation.
    /// </summary>
    /// <param name="installationId">The unique ID of the plugin installation.</param>
    /// <param name="tenantId">The tenant that owns this plugin installation.</param>
    /// <param name="pluginDefinitionId">The plugin definition ID for audit purposes.</param>
    /// <param name="permissions">Optional plugin-granted permissions (e.g., "data_store.read", "data_store.write").</param>
    /// <returns>A signed JWT string that can be validated by the global JWT middleware.</returns>
    string GeneratePluginToken(
        Guid installationId,
        Guid tenantId,
        Guid pluginDefinitionId,
        IEnumerable<string>? permissions = null
    );
}
