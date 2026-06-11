
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using FluentAssertions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Infrastructure.Persistence;
using Marketplace.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace API.IntegrationTests.Persistence;

public sealed class MarketplaceCategoryRepositoryTests
{
    [Fact]
    public async Task GetBySlugAsync_ShouldNotEagerLoadCategoryMappings()
    {
        var categoryId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var listingId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var developerId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            context.DeveloperProfiles.Add(CreateDeveloper(developerId));
            context.AppListings.Add(CreateListing(listingId, developerId, "First app"));
            context.AppCategories.Add(
                CreateCategory(categoryId, "Analytics", "analytics", sortOrder: 1)
            );
            context.AppCategoryMappings.Add(CreateMapping(listingId, categoryId));

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var repository = new AppCategoryRepository(context);

            var category = await repository.GetBySlugAsync("analytics");
            var missingCategory = await repository.GetBySlugAsync("missing");

            category.Should().NotBeNull();
            category!.Slug.Should().Be("analytics");
            category.CategoryMappings.Should().BeEmpty();
            missingCategory.Should().BeNull();
            context.ChangeTracker.Entries<AppCategory>().Should().BeEmpty();
            context.ChangeTracker.Entries<AppCategoryMapping>().Should().BeEmpty();
        }
    }

    [Fact]
    public async Task GetExistingIdsAsync_ShouldReturnOnlyExistingDistinctActiveIdsWithoutTracking()
    {
        var categoryAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var categoryBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var deletedCategoryId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var deletedCategory = CreateCategory(
                deletedCategoryId,
                "Deleted",
                "deleted",
                sortOrder: 3
            );
            deletedCategory.IsDeleted = true;

            context.AppCategories.AddRange(
                CreateCategory(categoryAId, "Analytics", "analytics", sortOrder: 1),
                CreateCategory(categoryBId, "Productivity", "productivity", sortOrder: 2),
                deletedCategory
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var repository = new AppCategoryRepository(context);

            var existingIds = await repository.GetExistingIdsAsync(
                new[]
                {
                    categoryAId,
                    Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                    categoryAId,
                    categoryBId,
                    deletedCategoryId,
                }
            );

            existingIds.Should().BeEquivalentTo(new[] { categoryAId, categoryBId });
            context.ChangeTracker.Entries<AppCategory>().Should().BeEmpty();
        }
    }

    [Fact]
    public async Task CreateAppListingCommandHandler_ShouldCreateMappingsForDistinctExistingCategoriesOnly()
    {
        var categoryAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var categoryBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var deletedCategoryId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var developerId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        await using (var context = CreateContext(databaseName, databaseRoot, tenantId))
        {
            var deletedCategory = CreateCategory(
                deletedCategoryId,
                "Deleted",
                "deleted",
                sortOrder: 3
            );
            deletedCategory.IsDeleted = true;

            context.DeveloperProfiles.Add(CreateDeveloper(developerId));
            context.AppCategories.AddRange(
                CreateCategory(categoryAId, "Analytics", "analytics", sortOrder: 1),
                CreateCategory(categoryBId, "Productivity", "productivity", sortOrder: 2),
                deletedCategory
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot, tenantId))
        {
            var handler = new CreateAppListingCommandHandler(
                new AppListingRepository(context),
                new DeveloperProfileRepository(context),
                new AppCategoryRepository(context),
                new MarketplaceUnitOfWork(context)
            );

            var result = await handler.Handle(
                new CreateAppListingCommand(
                    Guid.NewGuid(),
                    developerId,
                    "Analytics App",
                    "Fast reports",
                    "A reporting app",
                    "https://example.test/icon.png",
                    "1.0.0",
                    new List<Guid>
                    {
                        categoryAId,
                        categoryAId,
                        Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                        categoryBId,
                        deletedCategoryId,
                    }
                ),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            var listingId = result.Value;
            var mappings = await context.AppCategoryMappings
                .Where(mapping => mapping.AppListingId == listingId)
                .Select(mapping => mapping.AppCategoryId)
                .ToListAsync();

            mappings.Should().BeEquivalentTo(new[] { categoryAId, categoryBId });
        }
    }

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

    [Fact]
    public async Task GetByIdWithAppCountAsync_ShouldReturnExactCountWithoutTrackingRelationshipRows()
    {
        var categoryId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var emptyCategoryId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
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
                CreateCategory(categoryId, "Analytics", "analytics", sortOrder: 1),
                CreateCategory(emptyCategoryId, "Empty", "empty", sortOrder: 2)
            );
            context.AppCategoryMappings.AddRange(
                CreateMapping(listingOneId, categoryId),
                CreateMapping(listingTwoId, categoryId)
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var repository = new AppCategoryRepository(context);

            var result = await repository.GetByIdWithAppCountAsync(categoryId);
            var emptyResult = await repository.GetByIdWithAppCountAsync(emptyCategoryId);
            var missingResult = await repository.GetByIdWithAppCountAsync(Guid.NewGuid());

            result.Should().NotBeNull();
            result!.Value.Category.Slug.Should().Be("analytics");
            result.Value.AppCount.Should().Be(2);
            emptyResult.Should().NotBeNull();
            emptyResult!.Value.AppCount.Should().Be(0);
            missingResult.Should().BeNull();
            context.ChangeTracker.Entries<AppCategoryMapping>().Should().BeEmpty();
        }
    }

    private static SqlServerMarketplaceDbContext CreateContext(
        string databaseName,
        InMemoryDatabaseRoot databaseRoot,
        Guid? tenantId = null
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerMarketplaceDbContext>()
            .UseInMemoryDatabase(databaseName, databaseRoot)
            .Options;

        return new SqlServerMarketplaceDbContext(
            options,
            CreateDatabaseOptions(),
            tenantId.HasValue ? new TestCurrentUser(tenantId.Value) : null
        );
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

    private sealed class TestCurrentUser(Guid? tenantId) : ICurrentUser
    {
        public Guid? Id { get; } = Guid.Parse("22222222-2222-2222-2222-222222222222");

        public string? Username => "marketplace-category-test";

        public bool IsAuthenticated => true;

        public bool IsAdmin => true;

        public bool IsSuperAdmin => false;

        public bool IsSystemProtectedAdmin => false;

        public Guid? TenantId => tenantId;

        public Guid? ClaimTenantId => tenantId;

        public string? TenantHierarchyPath => null;

        public bool IncludeChildTenants => false;

        public Guid? ContextTenantId => null;

        public IEnumerable<string> Roles => Array.Empty<string>();

        public IEnumerable<string> Permissions => Array.Empty<string>();

        public bool HasPermission(string permission) => true;

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            CanAccessTenant(targetTenantId);

        public bool CanAccessTenant(Guid? targetTenantId) =>
            targetTenantId is null || targetTenantId == tenantId;

        public bool HasRole(string role) => false;

        public string? GetClaim(string claimType) => null;

        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();

        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();

        public string? IpAddress => "127.0.0.1";

        public string? UserAgent => "marketplace-category-test";
    }
}
