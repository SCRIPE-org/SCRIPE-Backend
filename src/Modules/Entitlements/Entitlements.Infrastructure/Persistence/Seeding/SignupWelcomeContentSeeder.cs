using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the backend-driven welcome + trust content for the signup welcome screen:
///   • one SignupWelcomeContent row (Key "default") — headline, subcopy, CTA, trusted-by counter
///   • a set of compliance SignupTrustMark badges (SOC 2, ISO 27001, GDPR, HIPAA)
///   • a set of SignupCustomerLogo entries pointing at the seeded placeholder wordmark SVGs
///
/// Safe to run multiple times (idempotent). Upsert strategy:
///   - Rows identified by stable Key. Scalar fields overwritten in place on update; new rows inserted.
///   - All seeded rows are IsSystem=true, IsActive=true.
///   - Trust marks / logos are seeded as IsRealData=false (preview placeholders). They still show
///     in the dev-default "Seeded" trust-signals mode; in "Live" mode only IsRealData=true rows show.
///
/// Bilingual (En/Ar) so the public welcome endpoint can localise.
/// </summary>
public static class SignupWelcomeContentSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var welcomeRepo = scope.ServiceProvider.GetRequiredService<ISignupWelcomeContentRepository>();
        var trustMarkRepo = scope.ServiceProvider.GetRequiredService<ISignupTrustMarkRepository>();
        var logoRepo = scope.ServiceProvider.GetRequiredService<ISignupCustomerLogoRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("SignupWelcomeContentSeeder");

        int created = 0, updated = 0;

        // ── Welcome content (single "default" row) ──────────────────────────────────
        var existingContent = await welcomeRepo.GetByKeyAsync("default");
        if (existingContent is not null)
        {
            existingContent.HeadlineEn = "Build your SCRIPE workspace";
            existingContent.HeadlineAr = "أنشئ مساحة عمل SCRIPE";
            existingContent.SubcopyEn = "One platform for your whole operation — set up in minutes, scale without limits.";
            existingContent.SubcopyAr = "منصة واحدة لإدارة عملك بالكامل — جاهزة خلال دقائق، وتتوسّع بلا حدود.";
            existingContent.CtaLabelEn = "Get started";
            existingContent.CtaLabelAr = "ابدأ الآن";
            existingContent.TrustedByCount = 2400;
            existingContent.TrustedByLabelEn = "teams run on SCRIPE";
            existingContent.TrustedByLabelAr = "فريق يعتمد على SCRIPE";
            existingContent.IsSystem = true;
            existingContent.IsActive = true;
            welcomeRepo.Update(existingContent);
            updated++;
        }
        else
        {
            await welcomeRepo.AddAsync(new SignupWelcomeContent
            {
                Id = Guid.NewGuid(),
                Key = "default",
                HeadlineEn = "Build your SCRIPE workspace",
                HeadlineAr = "أنشئ مساحة عمل SCRIPE",
                SubcopyEn = "One platform for your whole operation — set up in minutes, scale without limits.",
                SubcopyAr = "منصة واحدة لإدارة عملك بالكامل — جاهزة خلال دقائق، وتتوسّع بلا حدود.",
                CtaLabelEn = "Get started",
                CtaLabelAr = "ابدأ الآن",
                TrustedByCount = 2400,
                TrustedByLabelEn = "teams run on SCRIPE",
                TrustedByLabelAr = "فريق يعتمد على SCRIPE",
                IsSystem = true,
                IsActive = true,
            });
            created++;
        }
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        // ── Trust marks (compliance badges) ─────────────────────────────────────────
        var trustMarks = new[]
        {
            new TrustMarkDef("soc2",      TrustMarkKind.Compliance, "SOC 2 Type II", "اعتماد SOC 2 من النوع الثاني", "shield-check", 10),
            new TrustMarkDef("iso27001",  TrustMarkKind.Compliance, "ISO 27001",     "آيزو 27001",                 "shield",       20),
            new TrustMarkDef("gdpr",      TrustMarkKind.Compliance, "GDPR",          "اللائحة العامة لحماية البيانات", "lock",      30),
            new TrustMarkDef("hipaa",     TrustMarkKind.Compliance, "HIPAA",         "هيبا (HIPAA)",               "heart-pulse",  40),
        };

        foreach (var def in trustMarks)
        {
            var existing = await trustMarkRepo.GetByKeyAsync(def.Key);
            if (existing is not null)
            {
                existing.Kind = def.Kind;
                existing.LabelEn = def.LabelEn;
                existing.LabelAr = def.LabelAr;
                existing.IconKey = def.IconKey;
                existing.AssetUrl = null;
                existing.SortOrder = def.SortOrder;
                existing.IsSystem = true;
                existing.IsActive = true;
                trustMarkRepo.Update(existing);
                updated++;
            }
            else
            {
                await trustMarkRepo.AddAsync(new SignupTrustMark
                {
                    Id = Guid.NewGuid(),
                    Key = def.Key,
                    Kind = def.Kind,
                    LabelEn = def.LabelEn,
                    LabelAr = def.LabelAr,
                    IconKey = def.IconKey,
                    AssetUrl = null,
                    SortOrder = def.SortOrder,
                    IsSystem = true,
                    IsActive = true,
                    IsRealData = false,   // seeded preview placeholder
                });
                created++;
            }
        }
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        // ── Customer logos (placeholder wordmark SVGs served by the frontend) ────────
        var logos = new[]
        {
            new LogoDef("meridian",  "Meridian Health Group",   "/seed/logos/meridian.svg",  10),
            new LogoDef("atlas",     "Atlas Manufacturing",     "/seed/logos/atlas.svg",     20),
            new LogoDef("northwind", "Northwind Logistics",     "/seed/logos/northwind.svg", 30),
            new LogoDef("vanta",     "Vanta Financial",         "/seed/logos/vanta.svg",     40),
            new LogoDef("lumen",     "Lumen Retail",            "/seed/logos/lumen.svg",     50),
            new LogoDef("caduceus",  "Caduceus Clinics",        "/seed/logos/caduceus.svg",  60),
        };

        foreach (var def in logos)
        {
            var existing = await logoRepo.GetByKeyAsync(def.Key);
            if (existing is not null)
            {
                existing.Name = def.Name;
                existing.AssetUrl = def.AssetUrl;
                existing.SortOrder = def.SortOrder;
                existing.IsSystem = true;
                existing.IsActive = true;
                logoRepo.Update(existing);
                updated++;
            }
            else
            {
                await logoRepo.AddAsync(new SignupCustomerLogo
                {
                    Id = Guid.NewGuid(),
                    Key = def.Key,
                    Name = def.Name,
                    AssetUrl = def.AssetUrl,
                    SortOrder = def.SortOrder,
                    IsSystem = true,
                    IsActive = true,
                    IsRealData = false,   // seeded preview placeholder
                });
                created++;
            }
        }
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        logger.LogInformation(
            "SignupWelcomeContentSeeder: complete — {Created} created, {Updated} updated " +
            "(1 welcome row, {MarkCount} trust marks, {LogoCount} customer logos).",
            created, updated, trustMarks.Length, logos.Length);
    }

    // ── Internal seed definition records ────────────────────────────────────────────

    private sealed record TrustMarkDef(
        string Key,
        TrustMarkKind Kind,
        string LabelEn,
        string LabelAr,
        string? IconKey,
        int SortOrder);

    private sealed record LogoDef(
        string Key,
        string Name,
        string AssetUrl,
        int SortOrder);
}
