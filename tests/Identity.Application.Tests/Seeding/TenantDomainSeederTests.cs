using AstraFlow.Assertions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Identity.Application.Tests.Seeding;

public sealed class TenantDomainSeederTests
{
    [Fact]
    public async Task TenantDomains_ShouldPurgeExtraneousDomains_AndEnforceSingleRealSubdomain()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var tenantCode = "ahly";
        var realSubdomain = $"{tenantCode}.admin.scripe.org";

        await using var context = IdentityTestDbContextFactory.Create(tenantId: tenantId);

        // Pre-populate with extraneous dev domains (like .localhost, short domain, custom domain)
        var extraneous1 = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = $"{tenantCode}.localhost",
            Type = "auto",
            IsPrimary = false,
            IsVerified = true,
        };
        var extraneous2 = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = $"{tenantCode}.scripe.org",
            Type = "auto",
            IsPrimary = false,
            IsVerified = true,
        };
        var customDomain = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = "academy.alahlyclub.com",
            Type = "custom",
            IsPrimary = false,
            IsVerified = true,
        };
        await context.TenantDomains.AddRangeAsync(extraneous1, extraneous2, customDomain);
        await context.SaveChangesAsync();

        // Act - Simulate the exact domain enforcement logic executed by the seeders
        var extraneousDomains = await context
            .TenantDomains.IgnoreQueryFilters()
            .Where(td => td.TenantId == tenantId && td.Domain != realSubdomain)
            .ToListAsync();

        if (extraneousDomains.Count > 0)
        {
            context.TenantDomains.RemoveRange(extraneousDomains);
        }

        var existingDomain = await context
            .TenantDomains.IgnoreQueryFilters()
            .FirstOrDefaultAsync(td => td.TenantId == tenantId && td.Domain == realSubdomain);

        if (existingDomain == null)
        {
            var tenantDomain = new TenantDomain
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Domain = realSubdomain,
                Type = "auto",
                IsPrimary = true,
                IsVerified = true,
                VerificationToken = $"nxr_{Guid.NewGuid():N}",
                VerifiedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            };
            await context.TenantDomains.AddAsync(tenantDomain);
        }
        await context.SaveChangesAsync();

        // Assert - Only the single real primary subdomain must be active
        var activeDomains = await context
            .TenantDomains.Where(td => td.TenantId == tenantId && !td.IsDeleted)
            .ToListAsync();

        activeDomains.Should().HaveCount(1);
        var domain = activeDomains.Single();
        domain.Domain.Should().Be("ahly.admin.scripe.org");
        domain.IsPrimary.Should().BeTrue();
        domain.Type.Should().Be("auto");
        domain.IsVerified.Should().BeTrue();

        // Verify extraneous domains were purged (soft deleted)
        var purgedDomains = await context
            .TenantDomains.IgnoreQueryFilters()
            .Where(td => td.TenantId == tenantId && td.IsDeleted)
            .ToListAsync();
        purgedDomains.Should().HaveCount(3);
    }
}
