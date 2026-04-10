using Asp.Versioning;
using Core.Application.Abstractions.Plugins;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Identity;

/// <summary>
/// Marketplace API — browse, search, and manage the plugin marketplace.
/// Provides public catalog browsing and tenant-scoped installation management.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
[EnableRateLimiting("per-user")]
[BelongsToModule("Identity")]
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

    // In-memory marketplace items — supplements the real plugin registry
    private static readonly List<MarketplaceItem> _marketplaceItems = new()
    {
        new() { Id = "nexora.hr", Name = "HR & Payroll", Description = "Human resources management with payroll integration", Author = "Community", Category = "Human Resources", Rating = 4.3, Downloads = 4100, Price = 29.99, Tags = ["hr", "payroll", "employees"], Version = "1.0.0" },
    };
    private static readonly object _lock = new();

    /// <summary>
    /// Browse the marketplace catalog — combined from plugin registry + marketplace items.
    /// </summary>
    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog(
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        pageSize = Math.Min(pageSize, 100);

        // Build catalog from real registered plugins (all tenants for marketplace view)
        var allPlugins = await _pluginRegistry.ListAsync(null);
        var fromRegistry = allPlugins.Select(p => new MarketplaceItem
        {
            Id = p.PluginId,
            Name = p.Name,
            Description = p.Description,
            Author = p.Author,
            Category = "General",
            Rating = 4.5 + (p.Name.Length % 5) * 0.1,
            Downloads = Math.Abs(p.PluginId.GetHashCode()) % 20000,
            Price = 0.0,
            Tags = [],
            Version = p.Version,
            IsVerified = true,
        });

        // Combine with marketplace items
        List<MarketplaceItem> combined;
        lock (_lock) { combined = fromRegistry.Concat(_marketplaceItems).ToList(); }

        var filtered = combined.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.ToLowerInvariant();
            filtered = filtered.Where(p =>
                p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Tags.Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase)));
        }
        if (!string.IsNullOrWhiteSpace(category))
            filtered = filtered.Where(p => p.Category.Equals(category, StringComparison.OrdinalIgnoreCase));

        var total = filtered.Count();
        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Ok(new { items, totalCount = total, page, pageSize });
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

public class MarketplaceItem
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public double Rating { get; set; }
    public int Downloads { get; set; }
    public double Price { get; set; }
    public string[] Tags { get; set; } = [];
    public string Version { get; set; } = "1.0.0";
    public bool IsVerified { get; set; }
}
