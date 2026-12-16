using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Entitlements.Application.Projections;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Entitlements.Application.Tests.Repositories;

/// <summary>
/// SQLite-backed repository tests covering the Entitlements query, projection, and eager-loading
/// methods introduced so <c>Entitlements.Application</c> remains free of Entity Framework Core.
/// </summary>
public sealed class EntitlementsQueryRepositoryTests
{
    private static (SqliteConnection Connection, PostgreSqlEntitlementsDbContext Context) CreateDb()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connection)
            .Options;

        var currentUser = Substitute.For<ICurrentUser>();
        var context = new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            currentUser
        );
        context.Database.EnsureCreated();
        return (connection, context);
    }

    [Fact]
    public async Task EditionRepository_AnyByCategoryIdAsync_IgnoresSoftDeletedEditions()
    {
        var (connection, context) = CreateDb();
        await using (connection)
        await using (context)
        {
            var activeCategoryId = Guid.NewGuid();
            var deletedOnlyCategoryId = Guid.NewGuid();

            context.EditionCategories.AddRange(
                new EditionCategory
                {
                    Id = activeCategoryId,
                    Name = "sports",
                    DisplayNameEn = "Sports",
                },
                new EditionCategory
                {
                    Id = deletedOnlyCategoryId,
                    Name = "legacy",
                    DisplayNameEn = "Legacy",
                }
            );
            context.Editions.AddRange(
                new Edition
                {
                    Id = Guid.NewGuid(),
                    Name = "sports-pro",
                    EditionCategoryId = activeCategoryId,
                    IsDeleted = false,
                },
                new Edition
                {
                    Id = Guid.NewGuid(),
                    Name = "legacy-deleted",
                    EditionCategoryId = deletedOnlyCategoryId,
                    IsDeleted = true,
                }
            );
            await context.SaveChangesAsync();

            var repo = new EditionRepository(context);

            (await repo.AnyByCategoryIdAsync(activeCategoryId)).Should().BeTrue();
            (await repo.AnyByCategoryIdAsync(deletedOnlyCategoryId)).Should().BeFalse();
        }
    }

    [Fact]
    public async Task EditionRepository_GetProjectedPagedAsync_AppliesScopingOrderingAndProjection()
    {
        var (connection, context) = CreateDb();
        await using (connection)
        await using (context)
        {
            var tenantId = Guid.NewGuid();
            var otherTenantId = Guid.NewGuid();

            context.Editions.AddRange(
                new Edition
                {
                    Id = Guid.NewGuid(),
                    Name = "beta-pro",
                    DisplayNameEn = "Beta Pro",
                    TierLevel = 2,
                    IsSystem = false,
                    CreatedByTenantId = tenantId,
                    Scope = EditionScope.Commercial,
                },
                new Edition
                {
                    Id = Guid.NewGuid(),
                    Name = "alpha-starter",
                    DisplayNameEn = "Alpha Starter",
                    TierLevel = 1,
                    IsSystem = false,
                    CreatedByTenantId = tenantId,
                    Scope = EditionScope.Commercial,
                },
                new Edition
                {
                    Id = Guid.NewGuid(),
                    Name = "internal-plan",
                    DisplayNameEn = "Internal Plan",
                    TierLevel = 0,
                    IsSystem = false,
                    CreatedByTenantId = tenantId,
                    Scope = EditionScope.Internal,
                },
                new Edition
                {
                    Id = Guid.NewGuid(),
                    Name = "system-plan",
                    DisplayNameEn = "System Plan",
                    TierLevel = 0,
                    IsSystem = true,
                    CreatedByTenantId = tenantId,
                    Scope = EditionScope.Commercial,
                },
                new Edition
                {
                    Id = Guid.NewGuid(),
                    Name = "retired-plan",
                    DisplayNameEn = "Retired Alpha",
                    TierLevel = 1,
                    IsRetired = true,
                    IsSystem = false,
                    CreatedByTenantId = tenantId,
                    Scope = EditionScope.Commercial,
                },
                new Edition
                {
                    Id = Guid.NewGuid(),
                    Name = "other-tenant",
                    DisplayNameEn = "Other Tenant",
                    TierLevel = 1,
                    IsSystem = false,
                    CreatedByTenantId = otherTenantId,
                    Scope = EditionScope.Commercial,
                }
            );
            await context.SaveChangesAsync();

            var repo = new EditionRepository(context);
            var projection = new EditionListProjection();

            var (items, totalCount) = await repo.GetProjectedPagedAsync(
                page: 1,
                pageSize: 10,
                search: null,
                includeRetired: false,
                visibleToTenantId: tenantId,
                excludeSystemEditions: true,
                projection.Expression
            );

            totalCount.Should().Be(2);
            items.Select(x => x.Name).Should().ContainInOrder("alpha-starter", "beta-pro");

            var (searched, searchTotal) = await repo.GetProjectedPagedAsync(
                page: 1,
                pageSize: 10,
                search: "Retired",
                includeRetired: true,
                visibleToTenantId: tenantId,
                excludeSystemEditions: true,
                projection.Expression
            );

            searchTotal.Should().Be(1);
            searched.Should().ContainSingle(x => x.Name == "retired-plan");
        }
    }

    [Fact]
    public async Task EditionCategoryAndFeatureRepositories_PagedQueriesPreserveOrderingAndSearch()
    {
        var (connection, context) = CreateDb();
        await using (connection)
        await using (context)
        {
            context.EditionCategories.AddRange(
                new EditionCategory
                {
                    Id = Guid.NewGuid(),
                    Name = "second",
                    DisplayNameEn = "B Category",
                    SortOrder = 2,
                },
                new EditionCategory
                {
                    Id = Guid.NewGuid(),
                    Name = "first-b",
                    DisplayNameEn = "B First",
                    SortOrder = 1,
                },
                new EditionCategory
                {
                    Id = Guid.NewGuid(),
                    Name = "first-a",
                    DisplayNameEn = "A First",
                    SortOrder = 1,
                },
                new EditionCategory
                {
                    Id = Guid.NewGuid(),
                    Name = "deleted",
                    DisplayNameEn = "Deleted",
                    SortOrder = 0,
                    IsDeleted = true,
                }
            );
            context.Features.AddRange(
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = "CRM.Leads",
                    DisplayNameEn = "Leads",
                    Module = "CRM",
                    DefaultValue = "100",
                    SortOrder = 2,
                },
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = "CRM.Accounts",
                    DisplayNameEn = "Accounts",
                    Module = "CRM",
                    DefaultValue = "50",
                    SortOrder = 1,
                },
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = "CRM.Deleted",
                    DisplayNameEn = "Deleted",
                    Module = "CRM",
                    DefaultValue = "0",
                    SortOrder = 0,
                    IsDeleted = true,
                }
            );
            await context.SaveChangesAsync();

            var catRepo = new EditionCategoryRepository(context);
            var (categories, catTotal) = await catRepo.GetPagedAsync(1, 10, "   ");
            catTotal.Should().Be(3);
            categories.Select(c => c.Name).Should().ContainInOrder("first-a", "first-b", "second");

            var featureRepo = new FeatureRepository(context);
            var (features, featureTotal) = await featureRepo.GetProjectedPagedAsync(
                1,
                10,
                "CRM.",
                new FeatureListProjection().Expression
            );
            featureTotal.Should().Be(2);
            features.Select(f => f.Name).Should().ContainInOrder("CRM.Accounts", "CRM.Leads");
        }
    }

    [Fact]
    public async Task OnboardingQuestionRepository_GetWithOptionsTrackedAndUntracked_WorkAsExpected()
    {
        var (connection, context) = CreateDb();
        await using (connection)
        await using (context)
        {
            var questionId = Guid.NewGuid();
            var deletedId = Guid.NewGuid();
            context.OnboardingQuestions.AddRange(
                new OnboardingQuestion
                {
                    Id = questionId,
                    Key = "team_size",
                    LabelEn = "Team size",
                    LabelAr = "حجم الفريق",
                    Options = new List<OnboardingAnswerOption>
                    {
                        new()
                        {
                            Id = Guid.NewGuid(),
                            OnboardingQuestionId = questionId,
                            Value = "solo",
                            LabelEn = "Just me",
                            LabelAr = "أنا فقط",
                        },
                    },
                },
                new OnboardingQuestion
                {
                    Id = deletedId,
                    Key = "deleted_q",
                    LabelEn = "Deleted",
                    LabelAr = "محذوف",
                    IsDeleted = true,
                }
            );
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            var repo = new OnboardingQuestionRepository(context);

            var deleted = await repo.GetWithOptionsAsync(deletedId);
            deleted.Should().BeNull();

            var untracked = await repo.GetWithOptionsAsync(questionId);
            untracked.Should().NotBeNull();
            untracked!.Options.Should().ContainSingle(o => o.Value == "solo");
            context.ChangeTracker.Entries().Should().BeEmpty();

            var tracked = await repo.GetWithOptionsTrackedAsync(questionId);
            tracked.Should().NotBeNull();
            tracked!.Options.Should().ContainSingle(o => o.Value == "solo");
            context.Entry(tracked).State.Should().Be(EntityState.Unchanged);
        }
    }

    [Fact]
    public async Task RecommendationRuleRepository_GetAdminPagedAsync_IncludesInactiveAndFilters()
    {
        var (connection, context) = CreateDb();
        await using (connection)
        await using (context)
        {
            var categoryId = Guid.NewGuid();
            context.EditionCategories.Add(
                new EditionCategory
                {
                    Id = categoryId,
                    Name = "erp",
                    DisplayNameEn = "ERP",
                }
            );
            context.RecommendationRules.AddRange(
                new RecommendationRule
                {
                    Id = Guid.NewGuid(),
                    Name = "rule-b",
                    EditionCategoryId = categoryId,
                    ConditionJson = "{}",
                    ReasonEn = "Alpha reason",
                    ReasonAr = "سبب",
                    Priority = 2,
                    IsSystem = false,
                    IsActive = false,
                },
                new RecommendationRule
                {
                    Id = Guid.NewGuid(),
                    Name = "rule-a",
                    EditionCategoryId = categoryId,
                    ConditionJson = "{}",
                    ReasonEn = "Alpha first",
                    ReasonAr = "سبب",
                    Priority = 1,
                    IsSystem = true,
                    IsActive = true,
                },
                new RecommendationRule
                {
                    Id = Guid.NewGuid(),
                    Name = "rule-deleted",
                    EditionCategoryId = categoryId,
                    ConditionJson = "{}",
                    ReasonEn = "Alpha deleted",
                    ReasonAr = "سبب",
                    Priority = 0,
                    IsDeleted = true,
                }
            );
            await context.SaveChangesAsync();

            var repo = new RecommendationRuleRepository(context);
            var (allActiveAndInactive, totalCount) = await repo.GetAdminPagedAsync(
                page: 1,
                pageSize: 10,
                search: "Alpha",
                categoryId: categoryId,
                isSystem: null
            );

            totalCount.Should().Be(2);
            allActiveAndInactive.Select(r => r.Name).Should().ContainInOrder("rule-a", "rule-b");

            var (nonSystemOnly, nonSystemCount) = await repo.GetAdminPagedAsync(
                page: 1,
                pageSize: 10,
                search: null,
                categoryId: categoryId,
                isSystem: false
            );

            nonSystemCount.Should().Be(1);
            nonSystemOnly.Should().ContainSingle(r => r.Name == "rule-b" && !r.IsActive);
        }
    }
}
