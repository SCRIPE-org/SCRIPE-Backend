using Core.Application.Common;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Entitlements.Application.Queries.Onboarding.GetSignupWelcomeContent;

/// <summary>
/// Loads the active welcome content + trust marks + logos.
/// Mode priority: DB setting (SignupContentSettings) → config fallback → "Seeded".
/// </summary>
public sealed class GetSignupWelcomeContentQueryHandler(
    ISignupWelcomeContentRepository welcomeRepository,
    ISignupTrustMarkRepository trustMarkRepository,
    ISignupCustomerLogoRepository customerLogoRepository,
    ISignupContentSettingsRepository settingsRepository,
    IConfiguration configuration
) : IRequestHandler<GetSignupWelcomeContentQuery, Result<SignupWelcomeContentDto>>
{
    /// <summary>Config key used as a fallback when no DB settings row exists.</summary>
    public const string ModeConfigKey = "Signup:TrustSignals:Mode";

    public async Task<Result<SignupWelcomeContentDto>> Handle(
        GetSignupWelcomeContentQuery request,
        CancellationToken ct
    )
    {
        var content = await welcomeRepository.GetActiveAsync(ct);
        if (content is null)
            return Result.Failure<SignupWelcomeContentDto>(
                Error.NotFound(
                    "signup.welcome.not_found",
                    "No active signup welcome content is configured."
                )
            );

        var isArabic = string.Equals(request.Lang, "ar", StringComparison.OrdinalIgnoreCase);

        // DB row takes priority; config key is the legacy fallback.
        var realDataOnly = await ResolveLiveModeAsync(ct);

        var marks = await trustMarkRepository.GetActiveAsync(realDataOnly, ct);
        var logos = await customerLogoRepository.GetActiveAsync(realDataOnly, ct);

        var dto = new SignupWelcomeContentDto(
            Headline: isArabic ? content.HeadlineAr : content.HeadlineEn,
            Subcopy: isArabic ? content.SubcopyAr : content.SubcopyEn,
            CtaLabel: isArabic ? content.CtaLabelAr : content.CtaLabelEn,
            TrustedByCount: content.TrustedByCount,
            TrustedByLabel: isArabic ? content.TrustedByLabelAr : content.TrustedByLabelEn,
            TrustMarks: marks
                .Select(m => new SignupTrustMarkDto(
                    Key: m.Key,
                    Kind: m.Kind.ToString(),
                    Label: isArabic ? m.LabelAr : m.LabelEn,
                    IconKey: m.IconKey,
                    AssetUrl: m.AssetUrl
                ))
                .ToList(),
            CustomerLogos: logos
                .Select(l => new SignupCustomerLogoDto(
                    Key: l.Key,
                    Name: l.Name,
                    AssetUrl: l.AssetUrl
                ))
                .ToList()
        );

        return Result<SignupWelcomeContentDto>.Success(dto);
    }

    private async Task<bool> ResolveLiveModeAsync(CancellationToken ct)
    {
        var settings = await settingsRepository.GetDefaultAsync(ct);
        if (settings is not null)
            return string.Equals(settings.ContentMode, "Live", StringComparison.OrdinalIgnoreCase);

        var configMode = configuration[ModeConfigKey];
        return string.Equals(configMode, "Live", StringComparison.OrdinalIgnoreCase);
    }
}
