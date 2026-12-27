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
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        await using var context = IdentityTestDbContextFactory.Create(tenantId: null);
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Email = "platform-admin@example.test",
            Username = "platform-user",
            PasswordHash = "test-hash",
            IsActive = true,
            IsProtected = true,
            IsSuperUser = true,
        };
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Grant target",
            Code = "GRANT-TARGET",
        };
        context.Users.Add(user);
        context.Tenants.Add(tenant);
        var grant = new OperationalScopeGrant
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            User = user,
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

        Assert.False(await repository.HasActiveTenantContextGrantAsync(userId, tenantId));

        grant.ExpiresAt = DateTime.UtcNow.AddMinutes(5);
        await context.SaveChangesAsync();
        Assert.True(await repository.HasActiveTenantContextGrantAsync(userId, tenantId));

        grant.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await context.SaveChangesAsync();
        Assert.False(await repository.HasActiveTenantContextGrantAsync(userId, tenantId));

        grant.ExpiresAt = DateTime.UtcNow.AddMinutes(5);
        grant.GrantedAt = DateTime.UtcNow.AddMinutes(5);
        await context.SaveChangesAsync();
        Assert.False(await repository.HasActiveTenantContextGrantAsync(userId, tenantId));

        grant.GrantedAt = DateTime.UtcNow.AddMinutes(-1);
        grant.IsRevoked = true;
        await context.SaveChangesAsync();
        Assert.False(await repository.HasActiveTenantContextGrantAsync(userId, tenantId));

        grant.IsRevoked = false;
        await context.SaveChangesAsync();
        Assert.True(await repository.HasActiveTenantContextGrantAsync(userId, tenantId));
    }
}
