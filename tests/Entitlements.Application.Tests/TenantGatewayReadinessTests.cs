using Core.Application.Abstractions;
using Core.Application.Abstractions.Connections;
using Core.Application.Authorization;
using Core.Application.Services.Connections;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure;
using Entitlements.Infrastructure.Payment;
using Entitlements.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class TenantGatewayReadinessTests : IAsyncLifetime, IAsyncDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ICurrentUser _actor = Substitute.For<ICurrentUser>();
    private readonly IPermissionChecker _permissions = Substitute.For<IPermissionChecker>();
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _account = Guid.NewGuid();
    private PostgreSqlEntitlementsDbContext _db = null!;
    private TenantGatewayReadiness _readiness = null!;

    public async Task InitializeAsync()
    {
        _actor.Id.Returns(_userId);
        _actor.IsAuthenticated.Returns(true);
        _actor.TenantId.Returns(_tenant);
        _actor.EffectiveTenantId.Returns(_tenant);
        _permissions.HasPermission("tenant_payment_gateways.verify").Returns(true);
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            _actor
        );
        await _db.Database.EnsureCreatedAsync();
        _db.TenantPaymentGateways.AddRange(
            Gateway(_account, PaymentGatewayType.PayPal, "merchant-A"),
            Gateway(Guid.NewGuid(), PaymentGatewayType.Paymob, "merchant-B")
        );
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_ => DateTime.UtcNow);
        _readiness = new TenantGatewayReadiness(
            _db,
            _actor,
            _permissions,
            clock,
            new ConnectorRefreshCoordinator(),
            NullLogger<ConnectorPreCallGate>.Instance
        );
    }

    private TenantPaymentGateway Gateway(Guid id, PaymentGatewayType gateway, string merchant) =>
        new()
        {
            Id = id,
            TenantId = _tenant,
            Gateway = gateway,
            MerchantId = merchant,
            IsEnabled = true,
            IsVerified = true,
            IsTestMode = true,
            IsDefault = gateway == PaymentGatewayType.Paymob,
            EncryptedApiKey = "synthetic-ciphertext",
            EncryptedSecretKey = "synthetic-ciphertext",
        };

    private ConnectorOperationContext Context =>
        new(
            _tenant,
            _account,
            "paypal.sandbox",
            "merchant-A",
            "1.0.0",
            "gateway.readiness",
            "tenant_payment_gateways.verify",
            _userId,
            "readiness-test"
        );

    [Fact]
    public async Task ReadsOnlyExplicitVerifiedOwnerBindingAndIgnoresMarkedDefault()
    {
        var result = await _readiness.CheckAsync(Context);
        Assert.True(result.IsSuccess);
        Assert.Empty(_db.ChangeTracker.Entries());
        var second = await _db.TenantPaymentGateways.AsNoTracking().SingleAsync(x => x.IsDefault);
        var other = Context with
        {
            ConnectionId = second.Id,
            ExternalAccountId = "merchant-B",
            ProviderKey = "paymob.sandbox",
        };
        Assert.True((await _readiness.CheckAsync(other)).IsSuccess);
        Assert.False(
            (await _readiness.CheckAsync(other with { ConnectionId = _account })).IsSuccess
        );
    }

    [Fact]
    public async Task RejectsCrossTenantActorAccountAndEnvironmentWithoutFallback()
    {
        ConnectorOperationContext[] denied =
        [
            Context with
            {
                TenantId = Guid.NewGuid(),
            },
            Context with
            {
                ActorPrincipalId = Guid.NewGuid(),
            },
            Context with
            {
                ConnectionId = Guid.Empty,
            },
            Context with
            {
                ConnectionId = Guid.NewGuid(),
            },
            Context with
            {
                ProviderKey = "paypal.live",
            },
            Context with
            {
                ProviderKey = "stripe.sandbox",
            },
            Context with
            {
                ExternalAccountId = "merchant-a",
            },
            Context with
            {
                ExpectedPriorExternalAccountId = "merchant-B",
            },
            Context with
            {
                Purpose = "tenant_payment_gateways.configure",
            },
            Context with
            {
                RequiredCapability = "charge",
            },
            Context with
            {
                ContractVersion = "2.0.0",
            },
        ];
        foreach (var request in denied)
            Assert.False((await _readiness.CheckAsync(request)).IsSuccess);
    }

    [Fact]
    public async Task RechecksCurrentAuthorityAndDoesNotReusePreviousGrant()
    {
        Assert.True((await _readiness.CheckAsync(Context)).IsSuccess);
        _permissions.HasPermission("tenant_payment_gateways.verify").Returns(false);
        Assert.False((await _readiness.CheckAsync(Context)).IsSuccess);
        _permissions.HasPermission("tenant_payment_gateways.verify").Returns(true);
        _actor.EffectiveTenantId.Returns(Guid.NewGuid());
        Assert.False((await _readiness.CheckAsync(Context)).IsSuccess);
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("unverified")]
    [InlineData("removed")]
    [InlineData("missing-key")]
    [InlineData("missing-secret")]
    [InlineData("merchant-changed")]
    public async Task FailsClosedAfterOwnerStateChanges(string change)
    {
        var account = await _db.TenantPaymentGateways.SingleAsync(x => x.Id == _account);
        Assert.True((await _readiness.CheckAsync(Context)).IsSuccess);
        switch (change)
        {
            case "disabled":
                account.IsEnabled = false;
                break;
            case "unverified":
                account.IsVerified = false;
                break;
            case "removed":
                account.IsDeleted = true;
                break;
            case "missing-key":
                account.EncryptedApiKey = null;
                break;
            case "missing-secret":
                account.EncryptedSecretKey = null;
                break;
            case "merchant-changed":
                account.MerchantId = "merchant-B";
                break;
        }
        await _db.SaveChangesAsync();
        Assert.False((await _readiness.CheckAsync(Context)).IsSuccess);
    }

    [Fact]
    public async Task ScopedModuleConsumerCanCheckReadinessWithoutReplacingDefaultBindings()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddEntitlementsModule(new ConfigurationBuilder().Build());
        services.AddSingleton<EntitlementsDbContext>(_db);
        services.AddSingleton(_actor);
        services.AddSingleton(_permissions);
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_ => DateTime.UtcNow);
        services.AddSingleton(clock);
        services.AddSingleton<ConnectorRefreshCoordinator>();
        services.AddScoped<IConnectionBindingResolver, FailClosedConnectionBindingResolver>();
        services.AddScoped<IConnectorCredentialVault, FailClosedConnectorCredentialVault>();

        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        var consumer = scope.ServiceProvider.GetRequiredService<ITenantGatewayReadiness>();
        Assert.True((await consumer.CheckAsync(Context)).IsSuccess);
        Assert.Same(consumer, scope.ServiceProvider.GetRequiredService<ITenantGatewayReadiness>());
        Assert.IsType<FailClosedConnectionBindingResolver>(
            scope.ServiceProvider.GetRequiredService<IConnectionBindingResolver>()
        );
        Assert.IsType<FailClosedConnectorCredentialVault>(
            scope.ServiceProvider.GetRequiredService<IConnectorCredentialVault>()
        );
    }

    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();

    public async ValueTask DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
