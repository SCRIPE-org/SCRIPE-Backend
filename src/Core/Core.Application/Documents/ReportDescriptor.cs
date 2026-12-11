namespace Core.Application.Documents;

/// <summary>
/// Declarative metadata describing a registered module report dataset provider.
/// </summary>
public sealed record ReportDescriptor(
    string ReportKey,
    string OwningModule,
    string TitleEn,
    string TitleAr,
    string DescriptionEn,
    string DescriptionAr,
    DocumentArtifactClass ArtifactClass,
    string? RequiredFeature,
    string RequiredPermission,
    IReadOnlyList<DocumentFormat> SupportedFormats,
    DocumentOrientation DefaultOrientation = DocumentOrientation.Portrait,
    int? EstimatedMaxSyncRows = null
);
