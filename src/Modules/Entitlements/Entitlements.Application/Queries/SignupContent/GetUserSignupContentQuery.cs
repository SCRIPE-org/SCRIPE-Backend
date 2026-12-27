using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Queries.SignupContent;

/// <summary>
/// Returns the full user-facing signup content payload:
/// current content mode, welcome content, trust marks, and customer logos.
/// </summary>
public sealed record GetUserSignupContentQuery : IQuery<Result<UserSignupContentDto>>;

/// <summary>
/// Represents the UserSignupContentDto type.
/// </summary>
public sealed record UserSignupContentDto(
    string ContentMode,
    UserWelcomeContentDto WelcomeContent,
    IReadOnlyList<UserTrustMarkDto> TrustMarks,
    IReadOnlyList<UserCustomerLogoDto> CustomerLogos
);

/// <summary>
/// Defines utility methods and parameters for the User Welcome Content Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record UserWelcomeContentDto(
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
/// Defines utility methods and parameters for the User Trust Mark Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record UserTrustMarkDto(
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
/// Defines utility methods and parameters for the User Customer Logo Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record UserCustomerLogoDto(
    string Id,
    string Key,
    string Name,
    string AssetUrl,
    int SortOrder,
    bool IsSystem,
    bool IsRealData
);
