using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence.Repositories;

namespace Identity.Application.Tests;

public sealed class TenantContextGrantRepositoryTests
{
    [Fact]
    public async Task HasActiveTenantContextGrantAsync_RequiresFutureExpiryEvenWhenOtherGrantFieldsMatch()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        await using var context = IdentityTestDbContextFactory.Create(tenantId: null);
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Email = "platform-admin@example.test",
            Username = "platform-admin",
            PasswordHash = "test-hash",
            IsActive = true,
            IsProtected = true,
            IsSuperAdmin = true,
        };
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Grant target",
            Code = "GRANT-TARGET",
        };
        context.Users.Add(admin);
        context.Tenants.Add(tenant);
        var grant = new OperationalScopeGrant
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            Admin = admin,
            TenantId = tenantId,
            Tenant = tenant,
            TargetKind = OperationalScopeTargetKind.TenantContext,
            TargetId = tenantId,
            GrantedAt = DateTime.UtcNow.AddMinutes(-1),
            ExpiresAt = null,
        };
        context.OperationalScopeGrants.Add(grant);
        await context.SaveChangesAsync();

        var repository = new OperationalScopeGrantRepository(context);

        Assert.False(await repository.HasActiveTenantContextGrantAsync(adminId, tenantId));

        grant.ExpiresAt = DateTime.UtcNow.AddMinutes(5);
        await context.SaveChangesAsync();
        Assert.True(await repository.HasActiveTenantContextGrantAsync(adminId, tenantId));

        grant.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await context.SaveChangesAsync();
        Assert.False(await repository.HasActiveTenantContextGrantAsync(adminId, tenantId));

        grant.ExpiresAt = DateTime.UtcNow.AddMinutes(5);
        grant.GrantedAt = DateTime.UtcNow.AddMinutes(5);
        await context.SaveChangesAsync();
        Assert.False(await repository.HasActiveTenantContextGrantAsync(adminId, tenantId));

        grant.GrantedAt = DateTime.UtcNow.AddMinutes(-1);
        grant.IsRevoked = true;
        await context.SaveChangesAsync();
        Assert.False(await repository.HasActiveTenantContextGrantAsync(adminId, tenantId));

        grant.IsRevoked = false;
        await context.SaveChangesAsync();
        Assert.True(await repository.HasActiveTenantContextGrantAsync(adminId, tenantId));
    }
}
