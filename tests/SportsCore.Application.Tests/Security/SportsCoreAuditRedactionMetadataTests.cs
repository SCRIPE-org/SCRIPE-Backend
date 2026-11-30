using System.Reflection;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SportsCore.Domain.Entities;
using SportsCore.Infrastructure;
using SportsCore.Infrastructure.Persistence;
using SportsCore.Infrastructure.Persistence.Seeding;

namespace SportsCore.Application.Tests.Security;

public sealed class SportsCoreAuditRedactionMetadataTests
{
    private static readonly JsonSerializerOptions AuditOutboxJsonOptions = new(
        JsonSerializerDefaults.Web
    );

    [Fact]
    public void CoachSportProfile_LicenseNumber_CarriesAuditRedactedAttribute()
    {
        var prop = typeof(CoachSportProfile).GetProperty(
            nameof(CoachSportProfile.LicenseNumber),
            BindingFlags.Public | BindingFlags.Instance
        );

        prop.Should().NotBeNull();
        prop!
            .IsDefined(typeof(AuditRedactedAttribute), inherit: true)
            .Should()
            .BeTrue(
                "CoachSportProfile.LicenseNumber must carry [AuditRedacted] for transactional outbox audit masking"
            );
    }

    [Fact]
    public void CoachSportProfileDto_LicenseNumber_CarriesSensitiveOrRedactAttribute()
    {
        var prop = typeof(CoachSportProfileDto).GetProperty(
            nameof(CoachSportProfileDto.LicenseNumber),
            BindingFlags.Public | BindingFlags.Instance
        );

        prop.Should().NotBeNull();
        var hasMaskAttribute =
            prop!.IsDefined(typeof(AstraSensitiveAttribute), inherit: true)
            || prop.IsDefined(typeof(AstraRedactAttribute), inherit: true);

        hasMaskAttribute
            .Should()
            .BeTrue(
                "CoachSportProfileDto.LicenseNumber must carry [AstraSensitive] or [AstraRedact]"
            );
    }

    [Fact]
    public async Task AddSportsCoreModule_RegistersOutboxProcessing_AndExposesOutboxTableInMigrations()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "PostgreSql",
                    ["ConnectionStrings:DefaultConnection"] =
                        "Host=localhost;Database=scripe_unit_test;Username=postgres;Password=postgres",
                }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<OutboxContextRegistry>();
        services.AddSportsCoreModule(config);

        using var provider = services.BuildServiceProvider();
        var outboxRegistry = provider.GetRequiredService<OutboxContextRegistry>();
        outboxRegistry.ContextTypes.Should().Contain(typeof(SportsCoreDbContext));

        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AuditSportsCoreDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new AuditSportsCoreDbContext(
            options,
            new DatabaseOptions { Provider = "Sqlite", Schema = string.Empty }
        );
        var designTimeModel =
            db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;
        var outboxEntity = designTimeModel.FindEntityType(typeof(OutboxMessage));

        outboxEntity.Should().NotBeNull();
        outboxEntity!
            .IsTableExcludedFromMigrations()
            .Should()
            .BeFalse("SportsCoreDbContext must include outbox_messages in migrations");
    }

    [Fact]
    public async Task AuditableEntityInterceptor_RedactsCoachLicenseNumber_OnCreateAndUpdate()
    {
        const string originalLicense = "UEFA-PRO-SENSITIVE-001";
        const string updatedLicense = "UEFA-PRO-SENSITIVE-002";

        using var serviceProvider = new ServiceCollection().BuildServiceProvider();
        var interceptor = new AuditableEntityInterceptor(
            serviceProvider.GetRequiredService<IServiceScopeFactory>()
        );

        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AuditSportsCoreDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(interceptor)
            .Options;

        await using var context = new AuditSportsCoreDbContext(
            options,
            new DatabaseOptions { Provider = "Sqlite", Schema = string.Empty }
        );
        await context.Database.EnsureCreatedAsync();

        await SportsCoreModuleSeeder.SeedCanonicalTaxonomyAsync(context);
        context.Set<OutboxMessage>().RemoveRange(await context.Set<OutboxMessage>().ToListAsync());
        await context.SaveChangesAsync();

        var profile = new CoachSportProfile
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            StaffMemberId = Guid.NewGuid(),
            SportId = SportsCoreModuleSeeder.FootballId,
            QualificationLevel = "UEFA Pro",
            LicenseNumber = originalLicense,
            LicenseExpiryDate = new DateOnly(2028, 12, 31),
        };

        context.CoachSportProfiles.Add(profile);
        await context.SaveChangesAsync();

        var createMessage = Assert.Single(
            (await context.Set<OutboxMessage>().AsNoTracking().ToListAsync()).Where(m =>
                m.Content.Contains(nameof(CoachSportProfile), StringComparison.Ordinal)
            )
        );
        var createEvent = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
            createMessage.Content,
            AuditOutboxJsonOptions
        );

        createEvent.Should().NotBeNull();
        createEvent!.AuditLog.NewValues.Should().Contain("\"LicenseNumber\":\"[REDACTED]\"");
        createMessage.Content.Should().NotContain(originalLicense);

        context.Set<OutboxMessage>().RemoveRange(await context.Set<OutboxMessage>().ToListAsync());
        await context.SaveChangesAsync();

        profile.LicenseNumber = updatedLicense;
        await context.SaveChangesAsync();

        var updateMessage = Assert.Single(
            await context.Set<OutboxMessage>().AsNoTracking().ToListAsync()
        );
        var updateEvent = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
            updateMessage.Content,
            AuditOutboxJsonOptions
        );

        updateEvent.Should().NotBeNull();
        updateEvent!.AuditLog.OldValues.Should().Contain("\"LicenseNumber\":\"[REDACTED]\"");
        updateEvent.AuditLog.NewValues.Should().Contain("\"LicenseNumber\":\"[REDACTED]\"");
        updateMessage.Content.Should().NotContain(originalLicense);
        updateMessage.Content.Should().NotContain(updatedLicense);
    }

    private sealed class AuditSportsCoreDbContext : SportsCoreDbContext
    {
        public AuditSportsCoreDbContext(
            DbContextOptions<AuditSportsCoreDbContext> options,
            DatabaseOptions databaseOptions,
            ICurrentUser? currentUser = null
        )
            : base(options, databaseOptions, currentUser) { }

        protected override string? Schema => null;
    }
}
