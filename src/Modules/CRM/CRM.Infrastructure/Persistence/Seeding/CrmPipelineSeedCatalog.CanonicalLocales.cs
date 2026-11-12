using System.Diagnostics.CodeAnalysis;
using CRM.Domain.Constants;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Canonical localized display names and stage labels for CRM pipeline catalogs.
/// </summary>
public static partial class CrmPipelineSeedCatalog
{
    /// <summary>
    /// Attempts to resolve canonical Arabic label for known stage keys.
    /// </summary>
    public static bool TryGetCanonicalStageLabelAr(
        string stageKey,
        [NotNullWhen(true)] out string? labelAr
    ) => CanonicalStageLocales.TryGetStageLabelAr(stageKey, out labelAr);

    /// <summary>
    /// Attempts to resolve canonical Arabic name for known pipeline keys.
    /// </summary>
    public static bool TryGetCanonicalPipelineNameAr(
        string key,
        [NotNullWhen(true)] out string? nameAr
    ) => CanonicalStageLocales.TryGetPipelineNameAr(key, out nameAr);
}
