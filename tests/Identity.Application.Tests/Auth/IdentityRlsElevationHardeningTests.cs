using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Identity.Application.Commands.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Security;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests covering Identity RLS elevation hardening across cross-tenant setup email
/// resends, CIDR allowlist fail-closed lookup, and OpenIddict protocol endpoint scoping.
/// </summary>
public sealed class IdentityRlsElevationHardeningTests
{
    [Fact]
    public async Task ResendAccountSetupEmail_DeniesOutOfHierarchyTargetWithoutWriteElevation()
    {
        var adminId = Guid.NewGuid();
        var callerTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetByIdForAccountSetupAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = adminId,
                    TenantId = targetTenantId,
                    Email = "pending@tenant.example",
                }
            );

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-admin").Returns(adminId);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.TenantId.Returns(callerTenantId);
        currentUser.EffectiveTenantId.Returns(callerTenantId);
        currentUser.Id.Returns(Guid.NewGuid());

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .IsDescendantOrSameAsync(callerTenantId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var setupService = Substitute.For<IAccountSetupService>();
        var elevation = Substitute.For<IRlsElevationScope>();
        var readDisp = Substitute.For<IDisposable>();
        elevation.Begin(RlsElevationReason.IdentityResolution, Arg.Any<string>()).Returns(readDisp);

        var handler = new ResendAccountSetupEmailCommandHandler(
            adminRepo,
            enc,
            currentUser,
            hierarchy,
            setupService,
            NullLogger<ResendAccountSetupEmailCommandHandler>.Instance,
            elevation
        );

        var result = await handler.Handle(
            new ResendAccountSetupEmailCommand("enc-admin"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        readDisp.Received(1).Dispose();
        elevation
            .DidNotReceive()
            .Begin(RlsElevationReason.PlatformCrossTenant, Arg.Any<string>());
        await setupService
            .DidNotReceiveWithAnyArgs()
            .ResendSetupEmailAsync(default!, default);
    }

    [Fact]
    public async Task ResendAccountSetupEmail_ElevatesWriteForAuthorizedCrossTenantTarget()
    {
        var adminId = Guid.NewGuid();
        var callerTenantId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();

        var targetAdmin = new Admin
        {
            Id = adminId,
            TenantId = childTenantId,
            Email = "child@tenant.example",
        };
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetByIdForAccountSetupAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(targetAdmin);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-admin").Returns(adminId);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.TenantId.Returns(callerTenantId);
        currentUser.EffectiveTenantId.Returns(callerTenantId);
        currentUser.Id.Returns(Guid.NewGuid());

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .IsDescendantOrSameAsync(callerTenantId, childTenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var setupService = Substitute.For<IAccountSetupService>();
        setupService
            .ResendSetupEmailAsync(targetAdmin, Arg.Any<CancellationToken>())
            .Returns(
                new AccountSetupResendResult(
                    Success: true,
                    EmailSent: true,
                    MaskedEmail: "c***@tenant.example",
                    CooldownRemainingSeconds: null,
                    Message: "Sent"
                )
            );

        var elevation = Substitute.For<IRlsElevationScope>();
        var readDisp = Substitute.For<IDisposable>();
        var writeDisp = Substitute.For<IDisposable>();
        elevation.Begin(RlsElevationReason.IdentityResolution, Arg.Any<string>()).Returns(readDisp);
        elevation
            .Begin(RlsElevationReason.PlatformCrossTenant, Arg.Any<string>())
            .Returns(writeDisp);

        var handler = new ResendAccountSetupEmailCommandHandler(
            adminRepo,
            enc,
            currentUser,
            hierarchy,
            setupService,
            NullLogger<ResendAccountSetupEmailCommandHandler>.Instance,
            elevation
        );

        var result = await handler.Handle(
            new ResendAccountSetupEmailCommand("enc-admin"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        elevation
            .Received(1)
            .Begin(RlsElevationReason.PlatformCrossTenant, Arg.Any<string>());
        writeDisp.Received(1).Dispose();
    }

    [Fact]
    public async Task AdminCidrAllowlistService_ElevatesWithIdentityResolutionOnCacheMiss()
    {
        var adminId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<TestIdentityDbContext>()
            .UseInMemoryDatabase($"cidr-rls-{Guid.NewGuid():N}")
            .Options;
        await using var db = new TestIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "InMemory" }
        );
        db.AdminSecurityProfiles.Add(
            new AdminSecurityProfile
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                AllowedCidrsJson = "[\"198.51.100.0/24\"]",
            }
        );
        await db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var elevation = Substitute.For<IRlsElevationScope>();
        var disp = Substitute.For<IDisposable>();
        elevation.Begin(RlsElevationReason.IdentityResolution, Arg.Any<string>()).Returns(disp);

        var service = new AdminCidrAllowlistService(db, cache, elevation);
        var (allowed, _) = await service.EvaluateAsync(adminId, "203.0.113.5");

        allowed.Should().BeFalse();
        elevation
            .Received(1)
            .Begin(
                RlsElevationReason.IdentityResolution,
                "AdminCidrAllowlistService.GetCachedCidrs"
            );
        disp.Received(1).Dispose();
    }

    [Theory]
    [InlineData("/connect/authorize", true)]
    [InlineData("/connect/token", true)]
    [InlineData("/.well-known/openid-configuration", true)]
    [InlineData("/api/v1/tenants", false)]
    [InlineData("/api/v1/auth/login", false)]
    public async Task OpenIddictRlsStartupFilter_ElevatesOnlyProtocolEndpoints(
        string path,
        bool shouldElevate
    )
    {
        var elevation = Substitute.For<IRlsElevationScope>();
        var disp = Substitute.For<IDisposable>();
        elevation.Begin(RlsElevationReason.PreAuthLookup, Arg.Any<string>()).Returns(disp);

        var services = new ServiceCollection();
        services.AddSingleton(elevation);
        var sp = services.BuildServiceProvider();

        var appBuilder = new ApplicationBuilder(sp);
        var filter = new OpenIddictRlsStartupFilter();
        filter.Configure(app => app.Run(_ => Task.CompletedTask))(appBuilder);

        var ctx = new DefaultHttpContext { RequestServices = sp };
        ctx.Request.Path = path;

        await appBuilder.Build().Invoke(ctx);

        if (shouldElevate)
        {
            elevation
                .Received(1)
                .Begin(RlsElevationReason.PreAuthLookup, "OpenIddictServerEndpoint");
            disp.Received(1).Dispose();
        }
        else
        {
            elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);
        }
    }

    private sealed class TestIdentityDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions
    ) : IdentityDbContext(options, databaseOptions);
}
