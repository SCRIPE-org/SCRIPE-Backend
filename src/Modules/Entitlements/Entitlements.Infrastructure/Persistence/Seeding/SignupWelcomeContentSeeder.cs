using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the backend-driven welcome content for the signup welcome screen:
///   • one SignupWelcomeContent row (Key "default") — headline, subcopy, CTA
///
/// Trust marks and customer logos are NOT seeded — they require real certification
/// data and real customer approvals. The infrastructure (entities, API, admin UI)
/// remains in place so they can be added when available.
///
/// Safe to run multiple times (idempotent). Upsert strategy:
///   - Row identified by stable Key. Scalar fields overwritten in place on update.
///   - Seeded row is IsSystem=true, IsActive=true.
///
/// Bilingual (En/Ar) so the public welcome endpoint can localise.
/// </summary>
public static class SignupWelcomeContentSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var welcomeRepo =
            scope.ServiceProvider.GetRequiredService<ISignupWelcomeContentRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("SignupWelcomeContentSeeder");

        int created = 0,
            updated = 0;

        // ── Welcome content (single "default" row) ──────────────────────────────────
        var existingContent = await welcomeRepo.GetByKeyAsync("default");
        if (existingContent is not null)
        {
            existingContent.HeadlineEn = "Bring your club onto SCRIPE";
            existingContent.HeadlineAr = "انقل ناديك إلى SCRIPE";
            existingContent.SubcopyEn =
                "Sessions, squads, pitches and player development — set up your academy, club or venue in minutes.";
            existingContent.SubcopyAr =
                "الحصص والفرق والملاعب وتطوير اللاعبين — جهّز أكاديميتك أو ناديك أو منشأتك خلال دقائق.";
            existingContent.CtaLabelEn = "Get started";
            existingContent.CtaLabelAr = "ابدأ الآن";
            existingContent.TrustedByCount = 0;
            existingContent.TrustedByLabelEn = string.Empty;
            existingContent.TrustedByLabelAr = string.Empty;
            existingContent.IsSystem = true;
            existingContent.IsActive = true;
            welcomeRepo.Update(existingContent);
            updated++;
        }
        else
        {
            await welcomeRepo.AddAsync(
                new SignupWelcomeContent
                {
                    Id = Guid.NewGuid(),
                    Key = "default",
                    HeadlineEn = "Bring your club onto SCRIPE",
                    HeadlineAr = "انقل ناديك إلى SCRIPE",
                    SubcopyEn =
                        "Sessions, squads, pitches and player development — set up your academy, club or venue in minutes.",
                    SubcopyAr =
                        "الحصص والفرق والملاعب وتطوير اللاعبين — جهّز أكاديميتك أو ناديك أو منشأتك خلال دقائق.",
                    CtaLabelEn = "Get started",
                    CtaLabelAr = "ابدأ الآن",
                    TrustedByCount = 0,
                    TrustedByLabelEn = string.Empty,
                    TrustedByLabelAr = string.Empty,
                    IsSystem = true,
                    IsActive = true,
                }
            );
            created++;
        }
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        // NOTE: Trust marks and customer logos are intentionally NOT seeded.
        // Add them via the admin UI once real certifications/customer approvals are obtained.
        // The entities (SignupTrustMark, SignupCustomerLogo) and their APIs remain functional.

        logger.LogInformation(
            "SignupWelcomeContentSeeder: complete — {Created} created, {Updated} updated "
                + "(1 welcome row, 0 trust marks, 0 customer logos — real data only).",
            created,
            updated
        );
    }
}
