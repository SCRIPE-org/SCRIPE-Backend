using SportsCore.Domain.Entities;

namespace SportsCore.Infrastructure.Persistence.Seeding;

/// <summary>
/// Compatibility facade delegating canonical sports taxonomy seeding to <see cref="SportsCoreModuleSeeder"/>
/// without holding shared mutable <c>static readonly</c> EF entity instances.
/// </summary>
public static class SportsCoreDevDataSeeder
{
    public static readonly Guid FootballId = SportsCoreModuleSeeder.FootballId;
    public static readonly Guid BasketballId = SportsCoreModuleSeeder.BasketballId;
    public static readonly Guid SwimmingId = SportsCoreModuleSeeder.SwimmingId;
    public static readonly Guid TennisId = SportsCoreModuleSeeder.TennisId;
    public static readonly Guid MartialArtsId = SportsCoreModuleSeeder.MartialArtsId;
    public static readonly Guid PadelId = SportsCoreModuleSeeder.PadelId;
    public static readonly Guid BadmintonId = SportsCoreModuleSeeder.BadmintonId;
    public static readonly Guid TableTennisId = SportsCoreModuleSeeder.TableTennisId;
    public static readonly Guid HandballId = SportsCoreModuleSeeder.HandballId;
    public static readonly Guid SquashId = SportsCoreModuleSeeder.SquashId;

    public static IReadOnlyList<Sport> CanonicalSports =>
        SportsCoreModuleSeeder.CreateCanonicalSports();

    public static IReadOnlyList<Discipline> CanonicalDisciplines =>
        SportsCoreModuleSeeder.CreateCanonicalDisciplines();

    public static Task SeedAsync(SportsCoreDbContext context, CancellationToken ct = default) =>
        SportsCoreModuleSeeder.SeedCanonicalTaxonomyAsync(context, ct);
}
