using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Queries.Onboarding.GetSignupWelcomeContent;

/// <summary>
/// Query to retrieve the localized welcome + trust content for the signup welcome screen.
///
/// Localizes by <see cref="Lang"/> ("en" | "ar"). The set of trust marks and customer
/// logos returned honors the Signup:TrustSignals:Mode config flag:
///   • Seeded (dev default) → all active marks/logos.
///   • Live                 → only marks/logos flagged IsRealData.
/// </summary>
public sealed record GetSignupWelcomeContentQuery(
    string Lang = "en"
) : IQuery<Result<SignupWelcomeContentDto>>;
