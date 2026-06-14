using Core.Application.Common;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Entitlements.Application.Queries.Onboarding.GetSignupWelcomeContent;

/// <summary>
/// Handler for <see cref="GetSignupWelcomeContentQuery"/>.
///
/// Loads the active welcome content row plus the active trust marks and customer logos,
/// localizes labels by the requested language, and applies the Signup:TrustSignals:Mode
/// governance flag (Seeded | Live) to decide whether seeded-preview marks/logos are shown.
/// </summary>
public sealed class GetSignupWelcomeContentQueryHandler(
    ISignupWelcomeContentRepository welcomeRepository,
    ISignupTrustMarkRepository trustMarkRepository,
    ISignupCustomerLogoRepository customerLogoRepository,
    IConfiguration configuration
) : IRequestHandler<GetSignupWelcomeContentQuery, Result<SignupWelcomeContentDto>>
{
    /// <summary>Config key for the trust-signals governance flag.</summary>
    public const string ModeConfigKey = "Signup:TrustSignals:Mode";

    public async Task<Result<SignupWelcomeContentDto>> Handle(
        GetSignupWelcomeContentQuery request,
        CancellationToken ct)
    {
        var content = await welcomeRepository.GetActiveAsync(ct);
        if (content is null)
            return Result.Failure<SignupWelcomeContentDto>(
                Error.NotFound(
                    "signup.welcome.not_found",
                    "No active signup welcome content is configured."));

        var isArabic = string.Equals(request.Lang, "ar", StringComparison.OrdinalIgnoreCase);

        // Live mode → only marks/logos explicitly flagged as real data; Seeded (default) → all active.
        var realDataOnly = ResolveLiveMode(configuration);

        var marks = await trustMarkRepository.GetActiveAsync(realDataOnly, ct);
        var logos = await customerLogoRepository.GetActiveAsync(realDataOnly, ct);

        var dto = new SignupWelcomeContentDto(
            Headline: isArabic ? content.HeadlineAr : content.HeadlineEn,
            Subcopy: isArabic ? content.SubcopyAr : content.SubcopyEn,
            CtaLabel: isArabic ? content.CtaLabelAr : content.CtaLabelEn,
            TrustedByCount: content.TrustedByCount,
            TrustedByLabel: isArabic ? content.TrustedByLabelAr : content.TrustedByLabelEn,
            TrustMarks: marks.Select(m => new SignupTrustMarkDto(
                Key: m.Key,
                Kind: m.Kind.ToString(),
                Label: isArabic ? m.LabelAr : m.LabelEn,
                IconKey: m.IconKey,
                AssetUrl: m.AssetUrl
            )).ToList(),
            CustomerLogos: logos.Select(l => new SignupCustomerLogoDto(
                Key: l.Key,
                Name: l.Name,
                AssetUrl: l.AssetUrl
            )).ToList()
        );

        return Result<SignupWelcomeContentDto>.Success(dto);
    }

    /// <summary>
    /// Returns true when the trust-signals mode is "Live" (return real data only).
    /// Any other value — including the unset default — is treated as "Seeded" (show all).
    /// </summary>
    private static bool ResolveLiveMode(IConfiguration configuration)
    {
        var mode = configuration[ModeConfigKey];
        return string.Equals(mode, "Live", StringComparison.OrdinalIgnoreCase);
    }
}
