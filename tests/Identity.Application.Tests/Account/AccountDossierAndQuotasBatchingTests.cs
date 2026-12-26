using Core.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Account;

public sealed class AccountDossierAndQuotasBatchingTests
{
    [Fact]
    public async Task GetAccountDossier_CallsGetClubMembershipsAsyncExactlyOnceAcrossDossierAndPrincipalContext()
    {
        var ctx = new SovereignAccountTestContext();
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            FirstName = "Tariq",
            LastName = "Hassan",
            Email = "tariq@alahly.example",
            Username = "tariq",
        };
        var securityProfile = new UserSecurityProfile { UserId = adminId, TenantId = tenantId };
        var memberships = new List<UserClubMembershipReadModel>
        {
            new(
                MembershipId: Guid.NewGuid(),
                TenantId: tenantId,
                TenantName: "Al Ahly SC",
                TenantSlug: "alahly",
                EditionName: "Enterprise",
                RoleTitle: "Club Admin",
                IsPrimary: true,
                JoinedAtUtc: DateTime.UtcNow.AddDays(-30)
            ),
        };

        ctx.CurrentUser.Id.Returns(adminId);
        ctx.CurrentUser.IsAuthenticated.Returns(true);
        ctx.CurrentUser.TenantId.Returns(tenantId);
        ctx.CurrentUser.EffectiveTenantId.Returns(tenantId);
        ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        ctx.SovereignRepo.GetOrCreateSecurityProfileAsync(
                adminId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(securityProfile);
        ctx.AdminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        ctx.SovereignRepo.GetClubMembershipsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(memberships);
        ctx.TenantRepo.GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new Tenant { Id = tenantId, Name = "Al Ahly SC" });
        ctx.IdEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");

        var resolver = new AccountPrincipalContextResolver(
            ctx.SovereignRepo,
            ctx.IdEncryption,
            ctx.CurrentUser
        );
        var handler = new GetAccountDossierQueryHandler(
            ctx.CurrentUser,
            ctx.AdminRepo,
            ctx.SovereignRepo,
            ctx.IdEncryption,
            ctx.Mapper,
            ctx.Localizer,
            principalResolver: resolver
        );

        var result = await handler.Handle(new GetAccountDossierQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.ClubMemberships);
        await ctx
            .SovereignRepo.Received(1)
            .GetClubMembershipsAsync(adminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAccountPlan_PreloadsQuotaStatusesInSingleBatch_WithoutSerialGetQuotaStatusCalls()
    {
        var ctx = new SovereignAccountTestContext();
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            FirstName = "Omar",
            LastName = "Nasser",
            Email = "omar@alahly.example",
            Username = "omar",
        };

        ctx.CurrentUser.Id.Returns(adminId);
        ctx.CurrentUser.IsAuthenticated.Returns(true);
        ctx.CurrentUser.TenantId.Returns(tenantId);
        ctx.CurrentUser.EffectiveTenantId.Returns(tenantId);
        ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        ctx.AdminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        ctx.SovereignRepo.GetClubMembershipsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<UserClubMembershipReadModel>());
        ctx.SovereignRepo.GetResourceUsageCountsAsync(
                adminId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new TenantResourceUsageCounts(3, 2, 1, 0));
        ctx.TenantRepo.GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new Tenant { Id = tenantId, Name = "Al Ahly SC" });
        ctx.IdEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Identity.CustomerAccounts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(100);
        featureChecker
            .IsEnabledAsync(tenantId, "Venue.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(tenantId, "Venue.MaxReservationsPerMonth", Arg.Any<CancellationToken>())
            .Returns(500);

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusesByTenantAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<string, QuotaStatusSnapshot>(StringComparer.OrdinalIgnoreCase)
                {
                    [QuotaResourceTypes.CustomerAccount] = new QuotaStatusSnapshot(
                        true,
                        18,
                        2,
                        100,
                        80
                    ),
                    [QuotaResourceTypes.Reservation] = new QuotaStatusSnapshot(
                        true,
                        40,
                        5,
                        500,
                        455
                    ),
                }
            );

        var handler = new GetAccountPlanQueryHandler(
            ctx.CurrentUser,
            ctx.AdminRepo,
            ctx.SovereignRepo,
            ctx.Mapper,
            ctx.Localizer,
            featureChecker: featureChecker,
            idEncryption: ctx.IdEncryption,
            quotaCounterService: quotaCounter
        );

        var result = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var usersQuota = Assert.Single(
            result.Value.Quotas,
            q => q.QuotaCode == "Identity.CustomerAccounts.MaxPerTenant"
        );
        Assert.Equal(20, usersQuota.CurrentUsage);
        var venueQuota = Assert.Single(
            result.Value.Quotas,
            q => q.QuotaCode == "Venue.MaxReservationsPerMonth"
        );
        Assert.Equal(45, venueQuota.CurrentUsage);

        await quotaCounter
            .Received(1)
            .GetQuotaStatusesByTenantAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            );
        await quotaCounter
            .DidNotReceive()
            .GetQuotaStatusAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
