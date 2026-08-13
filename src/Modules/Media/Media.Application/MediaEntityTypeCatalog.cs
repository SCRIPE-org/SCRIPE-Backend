using Core.Application.Abstractions;

namespace Media.Application;

/// <summary>
/// Registers Media's entity types. Ships its own catalog per the pattern
/// CoreEntityTypeCatalog.cs documents for modules beyond the foundational three
/// (OrganizationCore/PartyKernel/Hrms).
///
/// Both keys share the "medias" permission resource on purpose, not by omission:
/// MediaPermissionProvider's own doc comment states "OWNED RESOURCES: medias" as
/// the whole module's only resource, and DownloadsController.CanBypassMediaViewPermission
/// confirms "medias.view" is the real (and only) gate on MediaFile reads too -- there
/// is no separate "media-files" resource anywhere in the seeded permission set, so
/// registering one here would authorize against a permission nobody can ever hold.
/// </summary>
public sealed class MediaEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("media.medias", "Media", "Media Asset", "أصل الوسائط", "medias");
        registry.Register("media.file", "Media", "Media File", "ملف الوسائط", "medias");
    }
}
