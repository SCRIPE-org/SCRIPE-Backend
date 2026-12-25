using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using NSubstitute;

namespace Core.Application.Tests;

public sealed class TenantContextGrantVerifierTests
{
    [Fact]
    public async Task HasActiveGrantAsync_RequiresActiveProtectedTenantlessSuperAdminAndExactGrant()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = null,
            IsActive = true,
            IsProtected = true,
            IsSuperAdmin = true,
        };
        var admins = Substitute.For<IUserRepository>();
        admins.GetByIdIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        grants
            .HasActiveTenantContextGrantAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        var verifier = new TenantContextGrantVerifier(admins, grants);

        var allowed = await verifier.HasActiveGrantAsync(adminId, tenantId);

        Assert.True(allowed);
        await grants
            .Received(1)
            .HasActiveTenantContextGrantAsync(adminId, tenantId, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, true, true, null)]
    [InlineData(true, false, true, null)]
    [InlineData(true, true, false, null)]
    [InlineData(true, true, true, "tenant-bound")]
    public async Task HasActiveGrantAsync_RejectsAdminsOutsideProtectedPlatformBoundary(
        bool isActive,
        bool isProtected,
        bool isSuperAdmin,
        string? tenantMarker
    )
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantMarker is null ? null : tenantId,
            IsActive = isActive,
            IsProtected = isProtected,
            IsSuperAdmin = isSuperAdmin,
        };
        var admins = Substitute.For<IUserRepository>();
        admins.GetByIdIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        var verifier = new TenantContextGrantVerifier(admins, grants);

        var allowed = await verifier.HasActiveGrantAsync(adminId, tenantId);

        Assert.False(allowed);
        await grants
            .DidNotReceiveWithAnyArgs()
            .HasActiveTenantContextGrantAsync(default, default, default);
    }

    [Fact]
    public async Task HasActiveGrantAsync_RejectsMissingAdminAndEmptyIdentifiers()
    {
        var adminId = Guid.NewGuid();
        var admins = Substitute.For<IUserRepository>();
        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        var verifier = new TenantContextGrantVerifier(admins, grants);

        Assert.False(await verifier.HasActiveGrantAsync(adminId, Guid.NewGuid()));
        Assert.False(await verifier.HasActiveGrantAsync(Guid.Empty, Guid.NewGuid()));
        Assert.False(await verifier.HasActiveGrantAsync(adminId, Guid.Empty));
        await grants
            .DidNotReceiveWithAnyArgs()
            .HasActiveTenantContextGrantAsync(default, default, default);
    }
}
