using Core.Application.Abstractions.Seeding;

namespace Media.Infrastructure.Providers;

/// <summary>
/// Media module menu provider.
///
/// MERGED INTO ADMIN WORKSPACE (was a standalone "media" workspace with a
/// single menu item). This also fixes a latent bug: the old standalone
/// Workspace.FeatureFlag was "Media.Access", but MediaFeatureProvider never
/// declared that key (only Media.Enabled, Media.MaxStorageMB, Media.MaxFileSizeMB,
/// Media.ImageProcessing.Enabled, Media.AllowedTypes) — so the standalone media
/// workspace could never be unlocked for any tenant. Merging into admin (which
/// is not feature-gated) removes the broken flag entirely.
///
/// GetMenuItems() is now intentionally EMPTY: IdentityMenuProvider's admin
/// workspace already has a fully-equivalent live "Media Library" group
/// (Slug: "media", Route: "/media") pointing at the exact same route this
/// module used to declare ("medias", Route: "/media"). Keeping both would have
/// (a) shown two redundant nav entries for the same page, and (b) collided on
/// the group Slug "media-group" — IdentityMenuProvider already uses that exact
/// Slug for its "Media Library" group, and MenuItemSeeder upserts by Slug
/// globally, so a second provider declaring "media-group" with different
/// NameEn/Icon/SortOrder would have silently overwritten Identity's row on
/// every seeder run (order-dependent). Removing this module's items avoids both.
///
/// The WorkspaceSeeder de-duplicates Workspace metadata by Key — it groups all
/// providers by Key and keeps only the FIRST-registered one's fields (see
/// WorkspaceSeeder.SyncAsync, GroupBy(w => w.Key).Select(g => g.First())).
/// Identity registers before Media in ModuleRegistration.cs, so
/// IdentityMenuProvider's admin definition always wins; this record mirrors it
/// exactly (byte-for-byte) so the shared upsert is a safe no-op regardless of
/// provider registration order.
/// </summary>
public sealed class MediaMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Media";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "admin",
            NameEn: "Administration",
            NameAr: "الإدارة",
            Icon: "ShieldCheck",
            SortOrder: 1,
            ColorHue: 270,
            ColorChroma: 0.22,
            HomeRoute: "/overview"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() => Array.Empty<MenuItemDefinition>();
}
