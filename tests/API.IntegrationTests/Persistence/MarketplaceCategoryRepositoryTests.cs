using Core.Infrastructure.Database;
using FluentAssertions;
using Marketplace.Domain.Entities;
using Marketplace.Infrastructure.Persistence;
using Marketplace.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace API.IntegrationTests.Persistence;

public sealed class MarketplaceCategoryRepositoryTests
{
    [Fact]
    public async Task GetAllWithAppCountAsync_ShouldCountMappingsWithoutTrackingRelationshipRows()
    {
        var categoryAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var categoryBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var listingOneId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var listingTwoId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var developerId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            context.DeveloperProfiles.Add(CreateDeveloper(developerId));
            context.AppListings.AddRange(
                CreateListing(listingOneId, developerId, "First app"),
                CreateListing(listingTwoId, developerId, "Second app")
            );
            context.AppCategories.AddRange(
                CreateCategory(categoryAId, "Analytics", "analytics", sortOrder: 2),
                CreateCategory(categoryBId, "Productivity", "productivity", sortOrder: 1)
            );
            context.AppCategoryMappings.AddRange(
                CreateMapping(listingOneId, categoryAId),
                CreateMapping(listingTwoId, categoryAId),
                CreateMapping(listingTwoId, categoryBId)
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var repository = new AppCategoryRepository(context);

            var categories = await repository.GetAllWithAppCountAsync();

            categories
                .Select(item => (item.Category.Slug, item.AppCount))
                .Should()
                .Equal(("productivity", 1), ("analytics", 2));
            context.ChangeTracker.Entries<AppCategoryMapping>().Should().BeEmpty();
        }
    }

    private static SqlServerMarketplaceDbContext CreateContext(
        string databaseName,
        InMemoryDatabaseRoot databaseRoot
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerMarketplaceDbContext>()
            .UseInMemoryDatabase(databaseName, databaseRoot)
            .Options;

        return new SqlServerMarketplaceDbContext(options, CreateDatabaseOptions());
    }

    private static DatabaseOptions CreateDatabaseOptions()
    {
        return new DatabaseOptions
        {
            Provider = nameof(DatabaseProvider.SqlServer),
            ConnectionString = "Data Source=:memory:",
        };
    }

    private static DeveloperProfile CreateDeveloper(Guid id)
    {
        return new DeveloperProfile
        {
            Id = id,
            TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            DeveloperName = "Marketplace Dev",
            SupportEmail = "support@example.test",
        };
    }

    private static AppListing CreateListing(Guid id, Guid developerId, string name)
    {
        return new AppListing
        {
            Id = id,
            PluginId = Guid.NewGuid(),
            DeveloperProfileId = developerId,
            Name = name,
            Tagline = $"{name} tagline",
            Description = $"{name} description",
            IconUrl = "https://example.test/icon.png",
            Version = "1.0.0",
            IsPublished = true,
        };
    }

    private static AppCategory CreateCategory(
        Guid id,
        string name,
        string slug,
        int sortOrder
    )
    {
        return new AppCategory
        {
            Id = id,
            NameEn = name,
            NameAr = name,
            Slug = slug,
            Icon = "box",
            Description = $"{name} apps",
            SortOrder = sortOrder,
        };
    }

    private static AppCategoryMapping CreateMapping(Guid listingId, Guid categoryId)
    {
        return new AppCategoryMapping
        {
            Id = Guid.NewGuid(),
            AppListingId = listingId,
            AppCategoryId = categoryId,
        };
    }
}
