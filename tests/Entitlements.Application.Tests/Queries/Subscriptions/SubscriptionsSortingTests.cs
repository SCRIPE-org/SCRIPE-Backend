using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;
using Entitlements.Application.Queries.Subscriptions.GetTenantSubscriptions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace Entitlements.Application.Tests.Queries.Subscriptions;

/// <summary>
/// Verifies allowlisted server-side sorting, tie-breaking, and unknown-key fallback for
/// <see cref="GetAllSubscriptionsQueryHandler"/> and <see cref="GetTenantSubscriptionsQueryHandler"/>.
/// </summary>
public sealed class SubscriptionsSortingTests
{
    [Fact]
    public async Task GetAllSubscriptions_SupportsAscDescTieBreakAndInvalidFallback()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var tenantC = Guid.NewGuid();
        var editionAlpha = new Edition
        {
            Id = Guid.NewGuid(),
            Name = "Alpha",
            Scope = EditionScope.Commercial,
        };
        var editionZed = new Edition
        {
            Id = Guid.NewGuid(),
            Name = "Zed",
            Scope = EditionScope.Commercial,
        };
        var baseTime = new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);

        var idLow = new Guid("00000000-0000-0000-0000-000000000001");
        var idHigh = new Guid("00000000-0000-0000-0000-000000000002");
        var idThird = new Guid("00000000-0000-0000-0000-000000000003");

        var subs = new List<TenantSubscription>
        {
            new()
            {
                Id = idHigh,
                TenantId = tenantB,
                EditionId = editionZed.Id,
                Edition = editionZed,
                Type = SubscriptionType.Monthly,
                Status = SubscriptionStatus.Active,
                TotalAmount = 100m,
                TotalAmountUsd = 100m,
                StartDate = baseTime,
                CreatedAt = baseTime.AddHours(1),
            },
            new()
            {
                Id = idLow,
                TenantId = tenantA,
                EditionId = editionAlpha.Id,
                Edition = editionAlpha,
                Type = SubscriptionType.Yearly,
                Status = SubscriptionStatus.Trialing,
                TotalAmount = 100m,
                TotalAmountUsd = 100m,
                StartDate = baseTime.AddDays(2),
                CreatedAt = baseTime.AddHours(3),
            },
            new()
            {
                Id = idThird,
                TenantId = tenantC,
                EditionId = editionAlpha.Id,
                Edition = editionAlpha,
                Type = SubscriptionType.Monthly,
                Status = SubscriptionStatus.Suspended,
                TotalAmount = 250m,
                TotalAmountUsd = 250m,
                StartDate = baseTime.AddDays(1),
                CreatedAt = baseTime.AddHours(2),
            },
        };

        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetAllSubscriptionsAsync(Arg.Any<CancellationToken>()).Returns(subs);

        var resolver = Substitute.For<ITenantInfoResolver>();
        resolver
            .GetInternalTenantIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());
        resolver
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<Guid, TenantBasicInfo>
                {
                    [tenantA] = new(tenantA, "Al-Ahly", "AHLY"),
                    [tenantB] = new(tenantB, "Maadi", "MAADI"),
                    [tenantC] = new(tenantC, "Zamalek", "ZAMALEK"),
                }
            );

        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        var handler = new GetAllSubscriptionsQueryHandler(
            repo,
            resolver,
            ids,
            FakeCurrentUser.SystemProtectedAdmin()
        );

        var ascTenant = await handler.Handle(
            new GetAllSubscriptionsQuery("tenantName", "asc"),
            CancellationToken.None
        );
        ascTenant.IsSuccess.Should().BeTrue();
        ascTenant
            .Value.Select(x => x.TenantName)
            .Should()
            .ContainInOrder("Al-Ahly", "Maadi", "Zamalek");

        var descTenant = await handler.Handle(
            new GetAllSubscriptionsQuery("tenantName", "DESC"),
            CancellationToken.None
        );
        descTenant.IsSuccess.Should().BeTrue();
        descTenant
            .Value.Select(x => x.TenantName)
            .Should()
            .ContainInOrder("Zamalek", "Maadi", "Al-Ahly");

        var tieAmount = await handler.Handle(
            new GetAllSubscriptionsQuery("totalAmount", "asc"),
            CancellationToken.None
        );
        tieAmount.IsSuccess.Should().BeTrue();
        tieAmount
            .Value.Select(x => x.Id)
            .Should()
            .ContainInOrder($"enc-{idLow}", $"enc-{idHigh}", $"enc-{idThird}");

        var fallback = await handler.Handle(
            new GetAllSubscriptionsQuery("unknownColumn", "asc"),
            CancellationToken.None
        );
        fallback.IsSuccess.Should().BeTrue();
        fallback
            .Value.Select(x => x.Id)
            .Should()
            .ContainInOrder($"enc-{idLow}", $"enc-{idThird}", $"enc-{idHigh}");
    }

    [Fact]
    public async Task GetTenantSubscriptions_SupportsAscDescAndInvalidFallback()
    {
        var tenantId = Guid.NewGuid();
        var baseTime = new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);
        var id1 = new Guid("00000000-0000-0000-0000-000000000001");
        var id2 = new Guid("00000000-0000-0000-0000-000000000002");

        var subs = new List<TenantSubscription>
        {
            new()
            {
                Id = id1,
                TenantId = tenantId,
                EditionId = Guid.NewGuid(),
                Edition = new Edition { Id = Guid.NewGuid(), Name = "Zed Plan" },
                TotalAmount = 50m,
                CreatedAt = baseTime.AddHours(2),
            },
            new()
            {
                Id = id2,
                TenantId = tenantId,
                EditionId = Guid.NewGuid(),
                Edition = new Edition { Id = Guid.NewGuid(), Name = "Alpha Plan" },
                TotalAmount = 300m,
                CreatedAt = baseTime.AddHours(1),
            },
        };

        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetAllForTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(subs);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("enc-tenant").Returns(tenantId);

        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<List<SubscriptionListResponse>>(Arg.Any<object>())
            .Returns(ci =>
                ((IEnumerable<TenantSubscription>)ci.Arg<object>())
                    .Select(s => new SubscriptionListResponse(
                        s.Id.ToString(),
                        tenantId.ToString(),
                        s.EditionId.ToString(),
                        s.Edition?.Name ?? "",
                        s.Type.ToString(),
                        s.Status.ToString(),
                        s.StartDate,
                        s.EndDate,
                        s.ExpiryBehavior.ToString(),
                        null,
                        false,
                        null,
                        null,
                        null,
                        s.CreatedAt,
                        s.Currency.ToString(),
                        s.BaseAmount,
                        s.AdjustmentAmount,
                        s.TotalAmount,
                        s.TotalAmountUsd,
                        s.ExchangeRateToUsd,
                        null,
                        0m,
                        s.RefundType.ToString(),
                        0m,
                        null,
                        null,
                        null,
                        null
                    ))
                    .ToList()
            );

        var handler = new GetTenantSubscriptionsQueryHandler(
            repo,
            ids,
            mapper,
            FakeCurrentUser.SystemProtectedAdmin()
        );

        var asc = await handler.Handle(
            new GetTenantSubscriptionsQuery("enc-tenant", "editionName", "asc"),
            CancellationToken.None
        );
        asc.IsSuccess.Should().BeTrue();
        asc.Value.Select(x => x.EditionName).Should().ContainInOrder("Alpha Plan", "Zed Plan");

        var desc = await handler.Handle(
            new GetTenantSubscriptionsQuery("enc-tenant", "totalAmount", "desc"),
            CancellationToken.None
        );
        desc.IsSuccess.Should().BeTrue();
        desc.Value.Select(x => x.EditionName).Should().ContainInOrder("Alpha Plan", "Zed Plan");

        var fallback = await handler.Handle(
            new GetTenantSubscriptionsQuery("enc-tenant", "invalid", "asc"),
            CancellationToken.None
        );
        fallback.IsSuccess.Should().BeTrue();
        fallback.Value.Select(x => x.EditionName).Should().ContainInOrder("Zed Plan", "Alpha Plan");
    }
}
