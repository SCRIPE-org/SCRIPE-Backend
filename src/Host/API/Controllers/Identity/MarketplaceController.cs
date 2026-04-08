using Core.Application.Abstractions.Plugins;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Identity;

/// <summary>
/// Marketplace API — browse, search, and manage the plugin marketplace.
/// Provides public catalog browsing and tenant-scoped installation management.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[EnableRateLimiting("per-user")]
public class MarketplaceController : ControllerBase
{
    private readonly IPluginRegistry _pluginRegistry;
    private readonly ILogger<MarketplaceController> _logger;

    public MarketplaceController(
        IPluginRegistry pluginRegistry,
        ILogger<MarketplaceController> logger)
    {
        _pluginRegistry = pluginRegistry;
        _logger = logger;
    }

    /// <summary>
    /// Browse the marketplace catalog — list available plugins with search, category, and rating filters.
    /// </summary>
    [HttpGet("catalog")]
    public IActionResult GetCatalog(
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        pageSize = Math.Min(pageSize, 100);

        // Static marketplace catalog — in production this would be from a marketplace database
        var catalog = new[]
        {
            new
            {
                Id = "nexora.analytics",
                Name = "Advanced Analytics",
                Description = "Real-time business intelligence dashboards",
                Author = "NEXORA Team",
                Category = "Analytics",
                Rating = 4.8,
                Downloads = 12500,
                Price = 0.0,
                IconUrl = "/api/files/plugins/analytics.svg",
                Tags = new[] { "analytics", "dashboard", "bi" },
                Version = "2.1.0",
                IsVerified = true
            },
            new
            {
                Id = "nexora.crm",
                Name = "CRM Module",
                Description = "Customer relationship management with pipeline tracking",
                Author = "NEXORA Team",
                Category = "Sales",
                Rating = 4.6,
                Downloads = 8200,
                Price = 0.0,
                IconUrl = "/api/files/plugins/crm.svg",
                Tags = new[] { "crm", "sales", "pipeline" },
                Version = "1.5.0",
                IsVerified = true
            },
            new
            {
                Id = "nexora.inventory",
                Name = "Inventory Management",
                Description = "Stock tracking, warehouse management, and reorder automation",
                Author = "NEXORA Team",
                Category = "Operations",
                Rating = 4.7,
                Downloads = 6300,
                Price = 0.0,
                IconUrl = "/api/files/plugins/inventory.svg",
                Tags = new[] { "inventory", "warehouse", "stock" },
                Version = "1.3.0",
                IsVerified = true
            },
            new
            {
                Id = "nexora.hr",
                Name = "HR & Payroll",
                Description = "Human resources management with payroll integration",
                Author = "Community",
                Category = "Human Resources",
                Rating = 4.3,
                Downloads = 4100,
                Price = 29.99,
                IconUrl = "/api/files/plugins/hr.svg",
                Tags = new[] { "hr", "payroll", "employees" },
                Version = "1.0.0",
                IsVerified = false
            },
            new
            {
                Id = "nexora.ecommerce",
                Name = "E-Commerce Engine",
                Description = "Full e-commerce platform with Stripe + PayPal integration",
                Author = "NEXORA Team",
                Category = "Commerce",
                Rating = 4.9,
                Downloads = 15600,
                Price = 0.0,
                IconUrl = "/api/files/plugins/ecommerce.svg",
                Tags = new[] { "ecommerce", "payments", "stripe" },
                Version = "3.0.0",
                IsVerified = true
            }
        };

        // Apply filters
        var filtered = catalog.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.ToLowerInvariant();
            filtered = filtered.Where(p =>
                p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Tags.Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            filtered = filtered.Where(p =>
                p.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
        }

        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Ok(new { items, totalCount = filtered.Count(), page, pageSize });
    }

    /// <summary>
    /// Get marketplace categories.
    /// </summary>
    [HttpGet("categories")]
    public IActionResult GetCategories()
    {
        var categories = new[]
        {
            new { Name = "Analytics", Count = 5, Icon = "chart-bar" },
            new { Name = "Sales", Count = 3, Icon = "trending-up" },
            new { Name = "Operations", Count = 4, Icon = "settings" },
            new { Name = "Human Resources", Count = 2, Icon = "users" },
            new { Name = "Commerce", Count = 6, Icon = "shopping-cart" },
            new { Name = "Security", Count = 3, Icon = "shield" },
            new { Name = "Communication", Count = 4, Icon = "message-circle" },
            new { Name = "Developer Tools", Count = 7, Icon = "code" },
        };

        return Ok(categories);
    }

    /// <summary>
    /// Get featured/trending plugins.
    /// </summary>
    [HttpGet("featured")]
    public IActionResult GetFeatured()
    {
        var featured = new[]
        {
            new { PluginId = "nexora.analytics", Reason = "Most Popular", Badge = "trending" },
            new { PluginId = "nexora.ecommerce", Reason = "Staff Pick", Badge = "recommended" },
            new { PluginId = "nexora.crm", Reason = "New Release", Badge = "new" },
        };

        return Ok(featured);
    }

    /// <summary>
    /// Get plugin details by marketplace ID.
    /// </summary>
    [HttpGet("catalog/{pluginId}")]
    public IActionResult GetPluginDetails(string pluginId)
    {
        // In production, this would query a marketplace database
        return Ok(new
        {
            Id = pluginId,
            Name = pluginId.Replace("nexora.", "").Replace(".", " "),
            Description = $"Detailed description for {pluginId}",
            Version = "1.0.0",
            Author = "NEXORA Team",
            Readme = "# Plugin Documentation\n\nFull documentation available after installation.",
            Screenshots = Array.Empty<string>(),
            Changelog = new[]
            {
                new { Version = "1.0.0", Date = "2026-01-01", Notes = "Initial release" }
            },
            RequiredPermissions = new[] { "plugins.install" },
            MinPlatformVersion = "1.0.0"
        });
    }
}
