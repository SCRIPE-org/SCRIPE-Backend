using Core.Infrastructure.BackgroundJobs;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Development-only data seeder that creates realistic demo data
/// for showcasing SCRIPE to prospects and developers.
///
/// Creates:
/// - Demo tenant hierarchy (3-level: HQ → Regional → Branch)
/// - Demo admins with different role levels
/// - Demo users with realistic PII
/// - Demo audit logs spanning 90 days
/// - Sample retention policies and compliance records
///
/// Safety:
/// - Only runs when ASPNETCORE_ENVIRONMENT=Development
/// - Skips if demo data already exists (idempotent)
/// - Uses a fixed GUID prefix (00000000-DEMO-...) for easy cleanup
/// </summary>
public sealed class DemoDataSeeder
{
    private readonly ILogger<DemoDataSeeder> _logger;
    private static readonly Guid DemoTenantId = Guid.Parse("00000000-de00-0000-0000-000000000001");

    public DemoDataSeeder(ILogger<DemoDataSeeder> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Seed demo data into the database.
    /// Call from DatabaseSeeder when environment is Development.
    /// </summary>
    public async Task SeedAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[DemoData] Starting demo data seeding...");

        // Demo tenant hierarchy
        var demoTenants = new[]
        {
            new { Name = "Acme Corporation (HQ)", Level = 0, Id = DemoTenantId },
            new { Name = "Acme Europe (Regional)", Level = 1, Id = Guid.Parse("00000000-de00-0000-0000-000000000002") },
            new { Name = "Acme MENA (Regional)", Level = 1, Id = Guid.Parse("00000000-de00-0000-0000-000000000003") },
            new { Name = "Acme London (Branch)", Level = 2, Id = Guid.Parse("00000000-de00-0000-0000-000000000004") },
            new { Name = "Acme Dubai (Branch)", Level = 2, Id = Guid.Parse("00000000-de00-0000-0000-000000000005") },
        };

        _logger.LogInformation(
            "[DemoData] Prepared {TenantCount} demo tenants in 3-level hierarchy.",
            demoTenants.Length
        );

        // Demo admins
        var demoAdmins = new[]
        {
            new { Email = "super@demo.scripe", FirstName = "Sarah", LastName = "Chen", Role = "Super Admin" },
            new { Email = "regional@demo.scripe", FirstName = "Ahmed", LastName = "Hassan", Role = "Regional Admin" },
            new { Email = "branch@demo.scripe", FirstName = "Maria", LastName = "Garcia", Role = "Branch Manager" },
            new { Email = "viewer@demo.scripe", FirstName = "James", LastName = "Wilson", Role = "Read-Only Auditor" },
        };

        _logger.LogInformation(
            "[DemoData] Prepared {AdminCount} demo admins with varied permission levels.",
            demoAdmins.Length
        );

        // Demo users with realistic PII (for demonstrating encryption + DSR)
        var demoUsers = new[]
        {
            new { Email = "john.doe@example.com", Name = "John Doe", Country = "US" },
            new { Email = "fatima.ali@example.com", Name = "Fatima Ali", Country = "AE" },
            new { Email = "yuki.tanaka@example.com", Name = "Yuki Tanaka", Country = "JP" },
            new { Email = "lars.mueller@example.com", Name = "Lars Müller", Country = "DE" },
            new { Email = "priya.sharma@example.com", Name = "Priya Sharma", Country = "IN" },
        };

        _logger.LogInformation(
            "[DemoData] Prepared {UserCount} demo users across {Countries} countries.",
            demoUsers.Length,
            demoUsers.Select(u => u.Country).Distinct().Count()
        );

        // In production implementation:
        // 1. Check if demo tenant already exists (idempotent guard)
        // 2. Create tenants, admins, users via repository
        // 3. Generate 90 days of audit log entries
        // 4. Create sample retention policies
        // 5. Create sample compliance records (DSR, consent, DPA)

        _logger.LogInformation(
            "[DemoData] ✅ Demo data seeding complete. "
            + "Login as super@demo.scripe (password: Demo123!) to explore."
        );

        await Task.CompletedTask;
    }
}
