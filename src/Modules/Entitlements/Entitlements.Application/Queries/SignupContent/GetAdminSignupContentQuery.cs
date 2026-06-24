using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Queries.SignupContent;

/// <summary>
/// Returns the full admin-facing signup content payload:
/// current content mode, welcome content, trust marks, and customer logos.
/// </summary>
public sealed record GetAdminSignupContentQuery : IQuery<Result<AdminSignupContentDto>>;

public sealed record AdminSignupContentDto(
    string ContentMode,
    AdminWelcomeContentDto WelcomeContent,
    IReadOnlyList<AdminTrustMarkDto> TrustMarks,
    IReadOnlyList<AdminCustomerLogoDto> CustomerLogos
);

/// <summary>
/// Data transfer object representing a admin welcome content dto.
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
/// Data transfer object representing a admin trust mark dto.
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
/// Data transfer object representing a admin customer logo dto.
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
