using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using NSubstitute;

namespace Core.Application.Tests;

public sealed class TenantContextGrantVerifierTests
{
    [Fact]
    public async Task HasActiveGrantAsync_RequiresActiveProtectedTenantlessSuperUserAndExactGrant()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = null,
            IsActive = true,
            IsProtected = true,
            IsSuperUser = true,
        };
        var users = Substitute.For<IUserRepository>();
        users.GetByIdIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        grants
            .HasActiveTenantContextGrantAsync(userId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        var verifier = new TenantContextGrantVerifier(users, grants);

        var allowed = await verifier.HasActiveGrantAsync(userId, tenantId);

        Assert.True(allowed);
        await grants
            .Received(1)
            .HasActiveTenantContextGrantAsync(userId, tenantId, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, true, true, null)]
    [InlineData(true, false, true, null)]
    [InlineData(true, true, false, null)]
    [InlineData(true, true, true, "tenant-bound")]
    public async Task HasActiveGrantAsync_RejectsUsersOutsideProtectedPlatformBoundary(
        bool isActive,
        bool isProtected,
        bool isSuperUser,
        string? tenantMarker
    )
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = tenantMarker is null ? null : tenantId,
            IsActive = isActive,
            IsProtected = isProtected,
            IsSuperUser = isSuperUser,
        };
        var users = Substitute.For<IUserRepository>();
        users.GetByIdIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        var verifier = new TenantContextGrantVerifier(users, grants);

        var allowed = await verifier.HasActiveGrantAsync(userId, tenantId);

        Assert.False(allowed);
        await grants
            .DidNotReceiveWithAnyArgs()
            .HasActiveTenantContextGrantAsync(default, default, default);
    }

    [Fact]
    public async Task HasActiveGrantAsync_RejectsMissingUserAndEmptyIdentifiers()
    {
        var userId = Guid.NewGuid();
        var users = Substitute.For<IUserRepository>();
        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        var verifier = new TenantContextGrantVerifier(users, grants);

        Assert.False(await verifier.HasActiveGrantAsync(userId, Guid.NewGuid()));
        Assert.False(await verifier.HasActiveGrantAsync(Guid.Empty, Guid.NewGuid()));
        Assert.False(await verifier.HasActiveGrantAsync(userId, Guid.Empty));
        await grants
            .DidNotReceiveWithAnyArgs()
            .HasActiveTenantContextGrantAsync(default, default, default);
    }
}
