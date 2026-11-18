using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class PriceBookVersionRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_RoundTripsAllFields()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceBookVersionRepository(context);
        var priceBookId = Guid.NewGuid();
        var version = new PriceBookVersion
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            PriceBookId = priceBookId,
            VersionNumber = 1,
            Status = PriceBookVersionStatus.Draft,
            EffectiveFromUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        await repo.AddAsync(version);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(version.Id);
        loaded.Should().NotBeNull();
        loaded!.PriceBookId.Should().Be(priceBookId);
        loaded.VersionNumber.Should().Be(1);
        loaded.Status.Should().Be(PriceBookVersionStatus.Draft);
    }

    [Fact]
    public async Task GetMaxVersionNumberAsync_ReturnsZero_WhenNoVersionsExistYet()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceBookVersionRepository(context);

        (await repo.GetMaxVersionNumberAsync(Guid.NewGuid())).Should().Be(0);
    }

    [Fact]
    public async Task GetMaxVersionNumberAsync_ReturnsHighestVersionForThatBookOnly()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceBookVersionRepository(context);
        var bookA = Guid.NewGuid();
        var bookB = Guid.NewGuid();

        await repo.AddAsync(
            new PriceBookVersion
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceBookId = bookA,
                VersionNumber = 1,
                EffectiveFromUtc = DateTime.UtcNow,
            }
        );
        await repo.AddAsync(
            new PriceBookVersion
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceBookId = bookA,
                VersionNumber = 2,
                EffectiveFromUtc = DateTime.UtcNow,
            }
        );
        await repo.AddAsync(
            new PriceBookVersion
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceBookId = bookB,
                VersionNumber = 7,
                EffectiveFromUtc = DateTime.UtcNow,
            }
        );
        await context.SaveChangesAsync();

        (await repo.GetMaxVersionNumberAsync(bookA)).Should().Be(2);
    }

    [Fact]
    public async Task GetEffectiveVersionAsync_ValidationPath_OnlyMatchesPublishedVersionWithinItsWindow()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceBookVersionRepository(context);
        var bookId = Guid.NewGuid();
        var asOf = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc);

        var draftButInWindow = new PriceBookVersion
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            PriceBookId = bookId,
            VersionNumber = 1,
            Status = PriceBookVersionStatus.Draft, // not published -- must not match
            EffectiveFromUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        var publishedButExpired = new PriceBookVersion
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            PriceBookId = bookId,
            VersionNumber = 2,
            Status = PriceBookVersionStatus.Published,
            EffectiveFromUtc = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EffectiveToUtc = new DateTime(2025, 12, 31, 0, 0, 0, DateTimeKind.Utc),
        };
        var publishedAndEffective = new PriceBookVersion
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            PriceBookId = bookId,
            VersionNumber = 3,
            Status = PriceBookVersionStatus.Published,
            EffectiveFromUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EffectiveToUtc = null,
        };

        await repo.AddAsync(draftButInWindow);
        await repo.AddAsync(publishedButExpired);
        await repo.AddAsync(publishedAndEffective);
        await context.SaveChangesAsync();

        var effective = await repo.GetEffectiveVersionAsync(bookId, asOf);

        effective.Should().NotBeNull();
        effective!.Id.Should().Be(publishedAndEffective.Id);
    }
}
