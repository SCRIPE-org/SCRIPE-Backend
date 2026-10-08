using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Queries.SignupContent;

/// <summary>
/// Returns the full admin-facing signup content payload:
/// current content mode, welcome content, trust marks, and customer logos.
/// </summary>
public sealed record GetAdminSignupContentQuery : IQuery<Result<AdminSignupContentDto>>;

/// <summary>
/// Represents the AdminSignupContentDto type.
/// </summary>
public sealed record AdminSignupContentDto(
    string ContentMode,
    AdminWelcomeContentDto WelcomeContent,
    IReadOnlyList<AdminTrustMarkDto> TrustMarks,
    IReadOnlyList<AdminCustomerLogoDto> CustomerLogos
);

/// <summary>
/// Defines utility methods and parameters for the Admin Welcome Content Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record AdminWelcomeContentDto(
    string Id,
    string Key,
    string HeadlineEn,
    string HeadlineAr,
    string SubcopyEn,
    string SubcopyAr,
    string CtaLabelEn,
    string CtaLabelAr,
    int TrustedByCount,
    string TrustedByLabelEn,
    string TrustedByLabelAr,
    bool IsSystem
);

/// <summary>
/// Defines utility methods and parameters for the Admin Trust Mark Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record AdminTrustMarkDto(
    string Id,
    string Key,
    string Kind,
    string LabelEn,
    string LabelAr,
    string? IconKey,
    string? AssetUrl,
    int SortOrder,
    bool IsSystem,
    bool IsRealData
);

/// <summary>
/// Defines utility methods and parameters for the Admin Customer Logo Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record AdminCustomerLogoDto(
    string Id,
    string Key,
    string Name,
    string AssetUrl,
    int SortOrder,
    bool IsSystem,
    bool IsRealData
);
