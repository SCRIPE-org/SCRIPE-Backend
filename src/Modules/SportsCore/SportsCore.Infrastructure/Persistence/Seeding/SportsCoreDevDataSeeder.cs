using Microsoft.EntityFrameworkCore;
using SportsCore.Domain.Entities;

namespace SportsCore.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds canonical sports and disciplines into the sovereign Sports Core schema.
/// </summary>
public static class SportsCoreDevDataSeeder
{
    public static readonly Guid FootballId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid BasketballId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid SwimmingId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid TennisId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid MartialArtsId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    public static readonly Guid PadelId = Guid.Parse("66666666-6666-6666-6666-666666666666");

    public static readonly IReadOnlyList<Sport> CanonicalSports = new[]
    {
        new Sport
        {
            Id = FootballId,
            Code = "FOOTBALL",
            NameEn = "Football (Soccer)",
            NameAr = "كرة القدم",
            DescriptionEn = "Association football and futsal programs",
            DescriptionAr = "برامج كرة القدم وكرة الصالات",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        new Sport
        {
            Id = BasketballId,
            Code = "BASKETBALL",
            NameEn = "Basketball",
            NameAr = "كرة السلة",
            DescriptionEn = "Standard and 3x3 basketball development",
            DescriptionAr = "تطوير مهارات كرة السلة القياسية و3 ضد 3",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        new Sport
        {
            Id = SwimmingId,
            Code = "SWIMMING",
            NameEn = "Swimming",
            NameAr = "السباحة",
            DescriptionEn = "Aquatic stroke development, endurance and squad training",
            DescriptionAr = "تطوير سباحة الحركات والتحمل وتدريب الفرق",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        new Sport
        {
            Id = TennisId,
            Code = "TENNIS",
            NameEn = "Tennis",
            NameAr = "التنس الأرضي",
            DescriptionEn = "Lawn and hard-court tennis coaching",
            DescriptionAr = "تدريب التنس الأرضي للملاعب الصلبة والترابية",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        new Sport
        {
            Id = MartialArtsId,
            Code = "MARTIAL_ARTS",
            NameEn = "Martial Arts",
            NameAr = "الفنون القتالية",
            DescriptionEn = "Karate, Taekwondo and self-defense disciplines",
            DescriptionAr = "الكاراتيه والتايكوندو والدفاع عن النفس",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        new Sport
        {
            Id = PadelId,
            Code = "PADEL",
            NameEn = "Padel Tennis",
            NameAr = "بادل تنس",
            DescriptionEn = "Padel training and doubles court strategy",
            DescriptionAr = "تدريب رياضة البادل واستراتيجية الملاعب الزوجية",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        }
    };

    public static readonly IReadOnlyList<Discipline> CanonicalDisciplines = new[]
    {
        // Football disciplines
        new Discipline
        {
            Id = Guid.Parse("11111111-aaaa-1111-1111-111111111111"),
            SportId = FootballId,
            Code = "11-A-SIDE",
            NameEn = "11-a-side Football",
            NameAr = "كرة القدم 11 ضد 11",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        new Discipline
        {
            Id = Guid.Parse("11111111-bbbb-1111-1111-111111111111"),
            SportId = FootballId,
            Code = "FUTSAL",
            NameEn = "Futsal / Indoor",
            NameAr = "كرة الصالات",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        // Swimming disciplines
        new Discipline
        {
            Id = Guid.Parse("33333333-aaaa-3333-3333-333333333333"),
            SportId = SwimmingId,
            Code = "LEARN_TO_SWIM",
            NameEn = "Learn to Swim (Foundational)",
            NameAr = "تعليم السباحة الأساسي",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        new Discipline
        {
            Id = Guid.Parse("33333333-bbbb-3333-3333-333333333333"),
            SportId = SwimmingId,
            Code = "COMPETITIVE_SQUAD",
            NameEn = "Competitive Swimming Squad",
            NameAr = "فريق السباحة التنافسي",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        // Basketball disciplines
        new Discipline
        {
            Id = Guid.Parse("22222222-aaaa-2222-2222-222222222222"),
            SportId = BasketballId,
            Code = "5X5_STANDARD",
            NameEn = "Standard 5x5 Basketball",
            NameAr = "كرة السلة القياسية 5 ضد 5",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        // Martial Arts disciplines
        new Discipline
        {
            Id = Guid.Parse("55555555-aaaa-5555-5555-555555555555"),
            SportId = MartialArtsId,
            Code = "KARATE",
            NameEn = "Karate (Shotokan / Kata)",
            NameAr = "كاراتيه",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        },
        new Discipline
        {
            Id = Guid.Parse("55555555-bbbb-5555-5555-555555555555"),
            SportId = MartialArtsId,
            Code = "TAEKWONDO",
            NameEn = "Taekwondo (WTF)",
            NameAr = "تايكوندو",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        }
    };

    public static async Task SeedAsync(SportsCoreDbContext context, CancellationToken ct = default)
    {
        foreach (var sport in CanonicalSports)
        {
            if (!await context.Sports.AnyAsync(s => s.Code == sport.Code, ct))
            {
                await context.Sports.AddAsync(sport, ct);
            }
        }

        await context.SaveChangesAsync(ct);

        foreach (var discipline in CanonicalDisciplines)
        {
            if (!await context.Disciplines.AnyAsync(d => d.SportId == discipline.SportId && d.Code == discipline.Code, ct))
            {
                await context.Disciplines.AddAsync(discipline, ct);
            }
        }

        await context.SaveChangesAsync(ct);
    }
}
