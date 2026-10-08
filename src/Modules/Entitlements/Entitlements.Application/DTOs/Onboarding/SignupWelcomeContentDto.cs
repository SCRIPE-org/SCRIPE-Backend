namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Localized welcome + trust content for the signup welcome screen.
/// Served anonymously from the public onboarding controller; respects the
/// Signup:TrustSignals:Mode flag (Seeded | Live) when selecting trust marks/logos.
/// </summary>
public sealed record SignupWelcomeContentDto(
    string Headline,
    string Subcopy,
    string CtaLabel,
    int TrustedByCount,
    string TrustedByLabel,
    IReadOnlyList<SignupTrustMarkDto> TrustMarks,
    IReadOnlyList<SignupCustomerLogoDto> CustomerLogos
);

/// <summary>A single localized compliance/trust badge.</summary>
/// <summary>
/// Represents the SignupTrustMarkDto type.
/// </summary>
public sealed record SignupTrustMarkDto(
    string Key,
    string Kind,
    string Label,
    string? IconKey,
    string? AssetUrl
);

/// <summary>A single customer logo entry.</summary>
/// <summary>
/// Represents the SignupCustomerLogoDto type.
/// </summary>
public sealed record SignupCustomerLogoDto(
    string Key,
    string Name,
    string AssetUrl
);
