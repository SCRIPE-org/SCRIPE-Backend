using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Services;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace API.UnitTests.Security;

public sealed class TenantCredentialUsageTests
{
    [Fact]
    public async Task OnlyLiveCredentialsInTheCurrentTenantCountAcrossOwnersAndStores()
    {
        var tenant = Guid.NewGuid();
        var other = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenant);
        var now = DateTime.UtcNow;
        var later = now.AddMinutes(1);
        var keyOptions = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var identityOptions = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var keys = new SqlServerIntegrationsDbContext(keyOptions, new DatabaseOptions(), user);
        await using var identity = new SqlServerIdentityDbContext(identityOptions, new DatabaseOptions(), user);

        PersonalAccessToken Token(Guid? owner, DateTime expiry) =>
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = owner,
                UserId = Guid.NewGuid(),
                Name = "Fixture",
                TokenHash = Guid.NewGuid().ToString("N"),
                TokenPrefix = "test",
                ExpiresAtUtc = expiry,
            };

        var revoked = Token(tenant, later);
        revoked.RevokedAtUtc = now;
        var deleted = Token(tenant, later);
        deleted.IsDeleted = true;
        identity.PersonalAccessTokens.AddRange(
            Token(tenant, later),
            Token(tenant, later),
            Token(tenant, now),
            Token(other, later),
            Token(null, later),
            revoked,
            deleted
        );
        for (var i = 0; i < 51; i++)
            identity.PersonalAccessTokens.Add(Token(tenant, now.AddHours(-1)));

        keys.ApiKeys.AddRange(
            new ApiKey { TenantId = tenant },
            new ApiKey { TenantId = tenant, ExpiresAt = later },
            new ApiKey { TenantId = tenant, ExpiresAt = now },
            new ApiKey { TenantId = tenant, RevokedAt = now },
            new ApiKey { TenantId = tenant, IsDeleted = true },
            new ApiKey { TenantId = other }
        );
        await identity.SaveChangesAsync();
        await keys.SaveChangesAsync();
        identity.ChangeTracker.Clear();
        keys.ChangeTracker.Clear();

        var usage = new TenantCredentialUsage(
            user,
            new ActiveApiKeyCountReader(keys),
            new ActivePersonalTokenCountReader(identity)
        );
        Assert.Equal(4, await usage.ReadAsync(tenant, now, default));
        Assert.Equal(1, await usage.ReadAsync(tenant, later, default));
        Assert.Null(await usage.ReadAsync(other, now, default));
        Assert.Null(await usage.ReadAsync(Guid.Empty, now, default));
        Assert.Empty(identity.ChangeTracker.Entries());
        Assert.Empty(keys.ChangeTracker.Entries());
    }
}
