using System.Reflection;
using API.Controllers;
using API.Filters;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Integrations.Application.Commands;
using Integrations.Application.DTOs;
using Integrations.Application.Queries;
using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Verifies API key FLS read/write resource parity, dual feature-gate enforcement,
/// AsNoTracking read repositories, and filtered daily chart aggregation.
/// </summary>
public sealed class ApiKeyAccessContractAndFlsTests
{
    [Theory]
    [InlineData("GET", "apikeys")]
    [InlineData("GET", "apikeys/{id}")]
    [InlineData("GET", "apikeys/{id}/stats")]
    [InlineData("GET", "apikeys/{id}/activity")]
    [InlineData("GET", "apikeys/{id}/chart-data")]
    [InlineData("POST", "apikeys")]
    [InlineData("PUT", "apikeys/{id}")]
    [InlineData("POST", "apikeys/{id}/rotate")]
    [InlineData("DELETE", "apikeys/{id}")]
    [InlineData("DELETE", "apikeys/{id}/permanent")]
    public void ApiKeyEndpointsResolveBothIntegrationsAndApiKeysFlsResources(
        string verb,
        string path
    )
    {
        var controllerType = typeof(IntegrationsController);
        var action = Assert.Single(
            controllerType.GetMethods(),
            method =>
                method
                    .GetCustomAttributes<HttpMethodAttribute>()
                    .Any(route => route.Template == path && route.HttpMethods.Contains(verb))
        );

        var metadata = new List<object>();
        metadata.AddRange(controllerType.GetCustomAttributes(inherit: true));
        metadata.AddRange(action.GetCustomAttributes(inherit: true));

        var httpContext = new DefaultHttpContext();
        httpContext.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(metadata), path));

        var resolved = EndpointResourceResolver.ResolveAll(httpContext);

        Assert.Contains("integrations", resolved);
        Assert.Contains("apikeys", resolved);
    }

    [Fact]
    public void IntegrationEndpointResolvesIntegrationsResourceOnly()
    {
        var controllerType = typeof(IntegrationsController);
        var action = controllerType.GetMethod(nameof(IntegrationsController.GetIntegrations))!;
        var metadata = new List<object>();
        metadata.AddRange(controllerType.GetCustomAttributes(inherit: true));
        metadata.AddRange(action.GetCustomAttributes(inherit: true));

        var httpContext = new DefaultHttpContext();
        httpContext.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(metadata), "integrations"));

        var resolved = EndpointResourceResolver.ResolveAll(httpContext);

        Assert.Equal(["integrations"], resolved);
    }

    [Fact]
    public async Task ReadRepositoryDetailQueriesUseAsNoTracking()
    {
        var tenantId = Guid.NewGuid();
        var keyId = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);

        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new SqlServerIntegrationsDbContext(options, new DatabaseOptions(), user);
        db.ApiKeys.Add(
            new ApiKey
            {
                Id = keyId,
                TenantId = tenantId,
                Name = "Key",
                Prefix = "pref",
                KeyHash = "hash",
                Scopes = "apikeys.view",
                ScopeChangeLogs =
                [
                    new ApiKeyScopeChangeLog
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = keyId,
                        TenantId = tenantId,
                        PreviousScopes = "apikeys.view",
                        NewScopes = "",
                        ChangedAt = DateTime.UtcNow,
                        ChangedByUserId = "u1",
                        ChangedByUserName = "User 1",
                    },
                ],
                DailyStats =
                [
                    new ApiKeyDailyStats
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = keyId,
                        TenantId = tenantId,
                        Date = DateOnly.FromDateTime(DateTime.UtcNow),
                        TotalHits = 3,
                        SuccessHits = 3,
                    },
                ],
            }
        );
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var repo = new ApiKeyReadRepository(db);
        Assert.NotNull(await repo.GetByIdWithScopeChangesAsync(keyId));
        Assert.Empty(db.ChangeTracker.Entries());

        Assert.NotNull(await repo.GetByIdWithDailyStatsAsync(keyId));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task DailyChartQueryHonorsEndpointAndStatusFiltersUsingUsageLogs()
    {
        var tenantId = Guid.NewGuid();
        var keyId = Guid.NewGuid();
        var start = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 12, 3, 23, 59, 59, DateTimeKind.Utc);
        var keyRepo = Substitute.For<IRepository<ApiKey, Guid>>();
        var readRepo = Substitute.For<IApiKeyReadRepository>();
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("opaque").Returns(keyId);
        keyRepo.GetByIdAsync(keyId, default).Returns(new ApiKey { Id = keyId, TenantId = tenantId });
        readRepo
            .GetUsageLogsInRangeAsync(keyId, start, end, default)
            .Returns(
                [
                    new ApiKeyUsageLog
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = keyId,
                        TenantId = tenantId,
                        Endpoint = "/api/v1/bookings",
                        Method = "GET",
                        StatusCode = 200,
                        ResponseTimeMs = 20,
                        RequestedAt = start.AddHours(2),
                    },
                    new ApiKeyUsageLog
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = keyId,
                        TenantId = tenantId,
                        Endpoint = "/api/v1/bookings",
                        Method = "GET",
                        StatusCode = 500,
                        ResponseTimeMs = 80,
                        RequestedAt = start.AddHours(3),
                    },
                    new ApiKeyUsageLog
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = keyId,
                        TenantId = tenantId,
                        Endpoint = "/api/v1/venues",
                        Method = "GET",
                        StatusCode = 200,
                        ResponseTimeMs = 10,
                        RequestedAt = start.AddHours(4),
                    },
                ]
            );

        var handler = new GetApiKeyChartDataQueryHandler(keyRepo, readRepo, ids);
        var result = await handler.Handle(
            new GetApiKeyChartDataQuery(
                "opaque",
                tenantId,
                ChartGranularity.Daily,
                start,
                end,
                EndpointFilter: "/bookings",
                StatusCodeGroup: "5xx"
            ),
            default
        );

        Assert.True(result.IsSuccess);
        var point = Assert.Single(result.Value);
        Assert.Equal(start, point.Period);
        Assert.Equal(1, point.TotalHits);
        Assert.Equal(0, point.SuccessHits);
        Assert.Equal(1, point.FailureHits);
        Assert.Equal(80, point.AvgResponseTimeMs);
        await readRepo
            .DidNotReceive()
            .GetDailyStatsInRangeAsync(Arg.Any<Guid>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FeatureCheckBehaviorBlocksTenantlessPlatformBypassOnApiKeys()
    {
        var features = Substitute.For<IFeatureChecker>();
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns((Guid?)null);
        user.ClaimTenantId.Returns((Guid?)null);
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.IsSuperUser.Returns(false);
        user.IsSystemProtectedUser.Returns(false);
        user.IsMembershipContext.Returns(false);
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("notAvailable");

        var behavior = new FeatureCheckBehavior<
            GetApiKeysQuery,
            Result<PagedResult<ApiKeyResponse>>
        >(features, user, localizer);
        var called = false;
        var result = await behavior.Handle(
            new GetApiKeysQuery(Guid.Empty, 1, 20),
            () =>
            {
                called = true;
                return Task.FromResult(
                    Result<PagedResult<ApiKeyResponse>>.Success(
                        new PagedResult<ApiKeyResponse>([], 0, 1, 20)
                    )
                );
            },
            default
        );

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
        Assert.False(called);
    }
}
