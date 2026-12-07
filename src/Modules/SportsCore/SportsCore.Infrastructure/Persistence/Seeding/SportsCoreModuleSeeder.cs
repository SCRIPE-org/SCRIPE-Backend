using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SportsCore.Domain.Entities;

namespace SportsCore.Infrastructure.Persistence.Seeding;

/// <summary>
/// Canonical production module seeder for SportsCore.
/// Applies pending SportsCore migrations and idempotently seeds the canonical
/// multi-sport taxonomy using fresh entity instances per execution.
/// </summary>
public sealed class SportsCoreModuleSeeder : IModuleSeeder
{
    public static readonly Guid FootballId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid BasketballId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid SwimmingId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid TennisId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid MartialArtsId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    public static readonly Guid PadelId = Guid.Parse("66666666-6666-6666-6666-666666666666");
    public static readonly Guid BadmintonId = Guid.Parse("77777777-7777-7777-7777-777777777777");
    public static readonly Guid TableTennisId = Guid.Parse("88888888-8888-8888-8888-888888888888");
    public static readonly Guid HandballId = Guid.Parse("99999999-9999-9999-9999-999999999999");
    public static readonly Guid SquashId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    /// <inheritdoc />
    public string ModuleName => "SportsCore";

    /// <inheritdoc />
    public int Order => 50;

    /// <inheritdoc />
    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("SportsCoreSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SportsCoreDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending SportsCore migrations...");
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }

        await SeedCanonicalTaxonomyAsync(context, ct);
        logger.LogInformation("SportsCore seeding complete");
    }

    /// <summary>
    /// Creates fresh canonical <see cref="Sport"/> entity instances for seeding.
    /// </summary>
    public static IReadOnlyList<Sport> CreateCanonicalSports()
    {
        var now = DateTime.UtcNow;
        return
        [
            new Sport
            {
                Id = FootballId,
                Code = "FOOTBALL",
                NameEn = "Football (Soccer)",
                NameAr = "كرة القدم",
                DescriptionEn = "Association football and futsal programs",
                DescriptionAr = "برامج كرة القدم وكرة الصالات",
                IsActive = true,
                CreatedAt = now,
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
                CreatedAt = now,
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
                CreatedAt = now,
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
                CreatedAt = now,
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
                CreatedAt = now,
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
                CreatedAt = now,
            },
            new Sport
            {
                Id = BadmintonId,
                Code = "BADMINTON",
                NameEn = "Badminton",
                NameAr = "تنس الريشة",
                DescriptionEn = "Singles and doubles badminton court training",
                DescriptionAr = "تدريب تنس الريشة الفردي والزوجي",
                IsActive = true,
                CreatedAt = now,
            },
            new Sport
            {
                Id = TableTennisId,
                Code = "TABLE_TENNIS",
                NameEn = "Table Tennis",
                NameAr = "تنس الطاولة",
                DescriptionEn = "Table tennis footwork, spin, and match play",
                DescriptionAr = "تدريب تنس الطاولة والمهارات والمباريات",
                IsActive = true,
                CreatedAt = now,
            },
            new Sport
            {
                Id = HandballId,
                Code = "HANDBALL",
                NameEn = "Handball",
                NameAr = "كرة اليد",
                DescriptionEn = "Team handball tactics, shooting, and goalkeeping",
                DescriptionAr = "تكتيكات كرة اليد والتصويب وحراسة المرمى",
                IsActive = true,
                CreatedAt = now,
            },
            new Sport
            {
                Id = SquashId,
                Code = "SQUASH",
                NameEn = "Squash",
                NameAr = "الاسكواش",
                DescriptionEn = "Indoor glass-court squash conditioning and technique",
                DescriptionAr = "تدريب الاسكواش واللياقة البدنية داخل الملاعب المغلقة",
                IsActive = true,
                CreatedAt = now,
            },
        ];
    }

    /// <summary>
    /// Creates fresh canonical <see cref="Discipline"/> entity instances for seeding.
    /// </summary>
    public static IReadOnlyList<Discipline> CreateCanonicalDisciplines()
    {
        var now = DateTime.UtcNow;
        return
        [
            // Football disciplines
            new Discipline
            {
                Id = Guid.Parse("11111111-aaaa-1111-1111-111111111111"),
                SportId = FootballId,
                Code = "11-A-SIDE",
                NameEn = "11-a-side Football",
                NameAr = "كرة القدم 11 ضد 11",
                IsActive = true,
                CreatedAt = now,
            },
            new Discipline
            {
                Id = Guid.Parse("11111111-bbbb-1111-1111-111111111111"),
                SportId = FootballId,
                Code = "FUTSAL",
                NameEn = "Futsal / Indoor",
                NameAr = "كرة الصالات",
                IsActive = true,
                CreatedAt = now,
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
                CreatedAt = now,
            },
            new Discipline
            {
                Id = Guid.Parse("33333333-bbbb-3333-3333-333333333333"),
                SportId = SwimmingId,
                Code = "COMPETITIVE_SQUAD",
                NameEn = "Competitive Swimming Squad",
                NameAr = "فريق السباحة التنافسي",
                IsActive = true,
                CreatedAt = now,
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
                CreatedAt = now,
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
                CreatedAt = now,
            },
            new Discipline
            {
                Id = Guid.Parse("55555555-bbbb-5555-5555-555555555555"),
                SportId = MartialArtsId,
                Code = "TAEKWONDO",
                NameEn = "Taekwondo (WTF)",
                NameAr = "تايكوندو",
                IsActive = true,
                CreatedAt = now,
            },
            // Venue & racquet/court expansion disciplines
            new Discipline
            {
                Id = Guid.Parse("77777777-aaaa-7777-7777-777777777777"),
                SportId = BadmintonId,
                Code = "BADMINTON_SINGLES",
                NameEn = "Badminton Singles",
                NameAr = "تنس الريشة فردي",
                IsActive = true,
                CreatedAt = now,
            },
            new Discipline
            {
                Id = Guid.Parse("77777777-bbbb-7777-7777-777777777777"),
                SportId = BadmintonId,
                Code = "BADMINTON_DOUBLES",
                NameEn = "Badminton Doubles",
                NameAr = "تنس الريشة زوجي",
                IsActive = true,
                CreatedAt = now,
            },
            new Discipline
            {
                Id = Guid.Parse("88888888-aaaa-8888-8888-888888888888"),
                SportId = TableTennisId,
                Code = "TABLE_TENNIS_SINGLES",
                NameEn = "Table Tennis Singles",
                NameAr = "تنس الطاولة فردي",
                IsActive = true,
                CreatedAt = now,
            },
            new Discipline
            {
                Id = Guid.Parse("99999999-aaaa-9999-9999-999999999999"),
                SportId = HandballId,
                Code = "INDOOR_HANDBALL",
                NameEn = "Indoor Handball",
                NameAr = "كرة اليد داخل الصالات",
                IsActive = true,
                CreatedAt = now,
            },
            new Discipline
            {
                Id = Guid.Parse("aaaaaaaa-bbbb-aaaa-aaaa-aaaaaaaaaaaa"),
                SportId = SquashId,
                Code = "SQUASH_SINGLES",
                NameEn = "Squash Singles",
                NameAr = "اسكواش فردي",
                IsActive = true,
                CreatedAt = now,
            },
        ];
    }

    /// <summary>
    /// Idempotently seeds canonical sports and disciplines into <paramref name="context"/>.
    /// </summary>
    public static async Task SeedCanonicalTaxonomyAsync(
        SportsCoreDbContext context,
        CancellationToken ct = default
    )
    {
        var existingSports = await context
            .Sports.IgnoreQueryFilters()
            .AsNoTracking()
            .Select(s => new { s.Id, s.Code })
            .ToListAsync(ct);

        var existingSportIds = existingSports.Select(s => s.Id).ToHashSet();
        var existingSportCodes = existingSports
            .Select(s => s.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var sport in CreateCanonicalSports())
        {
            if (!existingSportIds.Contains(sport.Id) && !existingSportCodes.Contains(sport.Code))
            {
                await context.Sports.AddAsync(sport, ct);
            }
        }

        await context.SaveChangesAsync(ct);

        var existingDisciplines = await context
            .Disciplines.IgnoreQueryFilters()
            .AsNoTracking()
            .Select(d => new
            {
                d.Id,
                d.SportId,
                d.Code,
            })
            .ToListAsync(ct);

        var existingDisciplineIds = existingDisciplines.Select(d => d.Id).ToHashSet();
        var existingDisciplineKeys = existingDisciplines
            .Select(d => (d.SportId, Code: d.Code.ToUpperInvariant()))
            .ToHashSet();

        foreach (var discipline in CreateCanonicalDisciplines())
        {
            var key = (discipline.SportId, discipline.Code.ToUpperInvariant());
            if (
                !existingDisciplineIds.Contains(discipline.Id)
                && !existingDisciplineKeys.Contains(key)
            )
            {
                await context.Disciplines.AddAsync(discipline, ct);
            }
        }

        await context.SaveChangesAsync(ct);
    }
}
