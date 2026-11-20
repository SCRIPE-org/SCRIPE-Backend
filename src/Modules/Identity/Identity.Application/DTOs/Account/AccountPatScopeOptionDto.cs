namespace Identity.Application.DTOs.Account;

/// <summary>
/// Capability-derived Personal Access Token scope option constrained by principal kind and caller permissions.
/// Carries full bilingual localization metadata (<c>NameEn</c>/<c>NameAr</c> and
/// <c>DescriptionEn</c>/<c>DescriptionAr</c>) alongside module/category taxonomy.
/// </summary>
/// <param name="Code">Canonical dot-delimited permission code (e.g., <c>analytics-events.view</c>).</param>
/// <param name="DisplayName">Primary English display name fallback.</param>
/// <param name="ModuleKey">Owning domain module key.</param>
/// <param name="Description">Primary English description fallback.</param>
/// <param name="IsPlatformOnly">Whether the capability is restricted to Platform Control Plane admins.</param>
/// <param name="NameEn">Human-readable English permission label.</param>
/// <param name="NameAr">Human-readable Arabic permission label.</param>
/// <param name="DescriptionEn">Detailed English explanation of what this scope allows.</param>
/// <param name="DescriptionAr">Detailed Arabic explanation of what this scope allows.</param>
/// <param name="Category">Logical permission administration category.</param>
/// <param name="Resource">Target resource segment.</param>
/// <param name="Action">Permitted operation action (e.g., <c>view</c>, <c>manage</c>).</param>
public sealed record AccountPatScopeOptionDto(
    string Code,
    string DisplayName,
    string ModuleKey,
    string? Description,
    bool IsPlatformOnly,
    string? NameEn = null,
    string? NameAr = null,
    string? DescriptionEn = null,
    string? DescriptionAr = null,
    string? Category = null,
    string? Resource = null,
    string? Action = null
);
