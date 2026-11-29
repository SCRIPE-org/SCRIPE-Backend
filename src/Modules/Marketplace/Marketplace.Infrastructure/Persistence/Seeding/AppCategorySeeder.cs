using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Marketplace.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds default marketplace categories if the AppCategories table is empty.
/// Called by <see cref="MarketplaceModuleSeeder"/> during startup and CLI seed operations.
/// Provides 10 bilingual (EN/AR) categories covering the core app ecosystem:
/// Productivity, Communication, Analytics, Security, Finance, HR, DevOps, CRM, Design, Utilities.
/// </summary>
public static class AppCategorySeeder
{
    /// <summary>
    /// Checks if any categories exist; if not, inserts the full set of 10 default categories
    /// with bilingual names, slugs, icons, and sort ordering.
    /// </summary>
    /// <param name="context">The Marketplace database context for data access.</param>
    /// <param name="logger">Logger for seed progress and skip notifications.</param>
    /// <param name="ct">Cancellation token for async operations.</param>
    public static async Task SeedIfEmptyAsync(
        MarketplaceDbContext context,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        if (await context.AppCategories.AnyAsync(ct))
        {
            logger.LogInformation("App categories already seeded — skipping.");
            return;
        }

        var categories = new List<AppCategory>
        {
            new()
            {
                Id = Guid.NewGuid(),
                NameEn = "Productivity",
                NameAr = "الإنتاجية",
                Slug = "productivity",
                Icon = "Zap",
                Description = "Tools that enhance workflow and productivity",
                SortOrder = 1,
            },
            new()
            {
                Id = Guid.NewGuid(),
                NameEn = "Communication",
                NameAr = "التواصل",
                Slug = "communication",
                Icon = "MessageSquare",
                Description = "Messaging, email, and collaboration tools",
                SortOrder = 2,
            },
            new()
            {
                Id = Guid.NewGuid(),
                NameEn = "Analytics",
                NameAr = "التحليلات",
                Slug = "analytics",
                Icon = "BarChart3",
                Description = "Data analysis, reporting, and visualization",
                SortOrder = 3,
            },
            new()
            {
                Id = Guid.NewGuid(),
                NameEn = "Security",
                NameAr = "الأمان",
                Slug = "security",
                Icon = "Shield",
                Description = "Security, compliance, and access control",
                SortOrder = 4,
            },
            new()
            {
                Id = Guid.NewGuid(),
                NameEn = "Finance",
                NameAr = "المالية",
                Slug = "finance",
                Icon = "DollarSign",
                Description = "Billing, invoicing, and financial management",
                SortOrder = 5,
            },
            new()
            {
                Id = Guid.NewGuid(),
                NameEn = "HR & People",
                NameAr = "الموارد البشرية",
                Slug = "hr-people",
                Icon = "Users",
                Description = "Human resources, hiring, and people management",
                SortOrder = 6,
            },
            new()
            {
                Id = Guid.NewGuid(),
                NameEn = "DevOps",
                NameAr = "ديف أوبس",
                Slug = "devops",
                Icon = "Terminal",
                Description = "CI/CD, monitoring, and infrastructure tools",
                SortOrder = 7,
            },
            new()
            {
                Id = Guid.NewGuid(),
                NameEn = "CRM",
                NameAr = "إدارة العملاء",
                Slug = "crm",
                Icon = "Contact",
                Description = "Customer relationship and lead management",
                SortOrder = 8,
            },
            new()
            {
                Id = Guid.NewGuid(),
                NameEn = "Design",
                NameAr = "التصميم",
                Slug = "design",
                Icon = "Palette",
                Description = "Design, prototyping, and creative tools",
                SortOrder = 9,
            },
            new()
            {
                Id = Guid.NewGuid(),
                NameEn = "Utilities",
                NameAr = "أدوات مساعدة",
                Slug = "utilities",
                Icon = "Wrench",
                Description = "General purpose tools and utilities",
                SortOrder = 10,
            },
        };

        await context.AppCategories.AddRangeAsync(categories, ct);
        await context.SaveChangesAsync(ct);

        logger.LogInformation("Seeded {Count} marketplace categories ✅", categories.Count);
    }
}
