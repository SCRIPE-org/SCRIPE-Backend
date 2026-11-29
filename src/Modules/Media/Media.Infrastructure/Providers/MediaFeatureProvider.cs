using Core.Application.Abstractions.Seeding;

namespace Media.Infrastructure.Providers;

/// <summary>
/// Media module feature provider.
/// </summary>
public sealed class MediaFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Media";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "Media.Enabled",
                "Media Module",
                "وحدة الوسائط",
                "Enable media/file upload module",
                null,
                "Boolean",
                "false",
                "Modules",
                600
            ),
            new(
                "Media.MaxStorageMB",
                "Max Storage (MB)",
                "الحد الأقصى للتخزين (ميجا)",
                "Maximum storage per tenant in MB (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                601
            ),
            new(
                "Media.MaxFileSizeMB",
                "Max File Size (MB)",
                "الحد الأقصى لحجم الملف (ميجا)",
                "Maximum single file upload size in MB",
                null,
                "Numeric",
                "0",
                "Quotas",
                602
            ),
            new(
                "Media.ImageProcessing.Enabled",
                "Image Processing",
                "معالجة الصور",
                "Enable image resizing and thumbnail generation",
                null,
                "Boolean",
                "false",
                "Modules",
                603
            ),
            new(
                "Media.AllowedTypes",
                "Allowed File Types",
                "أنواع الملفات المسموحة",
                "Allowed MIME types for uploads (comma-separated)",
                null,
                "String",
                "image/*,application/pdf,text/*",
                "Configuration",
                604
            ),
        ];
}
