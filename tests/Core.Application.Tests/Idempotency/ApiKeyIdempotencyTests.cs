using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Entities;
using Core.Infrastructure.Database;
using Core.Infrastructure.Locking;
using Integrations.Application.Commands;
using Integrations.Domain.Entities;
using Integrations.Infrastructure;
using Integrations.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Core.Application.Tests.Idempotency;

public sealed class ApiKeyIdempotencyTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly string _requestId = Guid.NewGuid().ToString("N");

    [Fact]
    public Task DuplicateCreateDoesNotIssueAnotherKeyOrReplayTheSecret() =>
        VerifyRetryAsync<CreateApiKeyCommand, CreateApiKeyCommandHandler>(() =>
            new CreateApiKeyCommand(_tenantId, "Reports", "apikeys.view", 30)
            {
                IdempotencyKey = _requestId,
            }
        );

    [Fact]
    public Task DuplicateRotationDoesNotReplaceTheNewKeyOrReplayTheSecret()
    {
        var existing = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Name = "Reports",
            Scopes = "apikeys.view",
            Prefix = "previous",
            KeyHash = "previous",
        };
        return VerifyRetryAsync<RotateApiKeyCommand, RotateApiKeyCommandHandler>(
            () =>
                new RotateApiKeyCommand(existing.Id.ToString(), _tenantId)
                {
                    IdempotencyKey = _requestId,
                },
            existing
        );
    }

    private async Task VerifyRetryAsync<TCommand, THandler>(
        Func<TCommand> command,
        ApiKey? existing = null
    )
        where TCommand : ICommand<CreateApiKeyResult>
        where THandler : class, IRequestHandler<TCommand, Result<CreateApiKeyResult>>
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var cache = Substitute.For<ICacheService>();
        await using var services = BuildProvider(connection, cache);
        await using (var seed = services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
            await db.Database.EnsureCreatedAsync();
            if (existing != null)
            {
                db.ApiKeys.Add(existing);
                await db.SaveChangesAsync();
            }
        }

        var executions = 0;
        async Task<Result<CreateApiKeyResult>> SendAsync()
        {
            await using var scope = services.CreateAsyncScope();
            var provider = scope.ServiceProvider;
            var behavior = ActivatorUtilities.CreateInstance<
                IdempotencyBehavior<TCommand, Result<CreateApiKeyResult>>
            >(provider);
            var request = command();
            return await behavior.Handle(
                request,
                () =>
                {
                    executions++;
                    return ActivatorUtilities
                        .CreateInstance<THandler>(provider)
                        .Handle(request, default);
                },
                default
            );
        }

        var first = await SendAsync();
        first.IsSuccess.Should().BeTrue();
        string.IsNullOrWhiteSpace(first.Value.PlainTextKey).Should().BeFalse();
        var issued = await ReadKeyAsync(services);
        issued.Id.ToString().Should().Be(first.Value.Id);
        if (existing != null)
        {
            issued.Id.Should().Be(existing.Id);
            (issued.KeyHash != existing.KeyHash).Should().BeTrue();
        }

        var duplicate = await SendAsync();
        duplicate.IsFailure.Should().BeTrue();
        duplicate.Error.Code.Should().Be("idempotency.non_replayable_secret");
        executions.Should().Be(1);
        var retained = await ReadKeyAsync(services);
        retained.Id.Should().Be(issued.Id);
        (retained.KeyHash == issued.KeyHash).Should().BeTrue();

        await cache
            .DidNotReceive()
            .SetAsync(
                Arg.Any<string>(),
                Arg.Any<PipelineIdempotencyReceipt>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            );
    }

    private async Task<ApiKey> ReadKeyAsync(ServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        var receipt = await db.Set<ModuleIdempotencyReceipt>().AsNoTracking().SingleAsync();
        receipt.TenantId.Should().Be(_tenantId);
        receipt.Status.Should().Be(IdempotencyReceiptStatus.NonReplayable);
        // Never include the snapshot or credential in assertion diagnostics.
        (receipt.SnapshotJson is null)
            .Should()
            .BeTrue();
        var key = await db.ApiKeys.AsNoTracking().SingleAsync();
        key.TenantId.Should().Be(_tenantId);
        return key;
    }

    private ServiceProvider BuildProvider(SqliteConnection connection, ICacheService cache)
    {
        var actor = Substitute.For<ICurrentUser>();
        actor.IsAuthenticated.Returns(true);
        actor.Id.Returns(Guid.NewGuid());
        actor.TenantId.Returns(_tenantId);
        actor.EffectiveTenantId.Returns(_tenantId);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString());
        ids.TryDecrypt(Arg.Any<string>()).Returns(call => Guid.Parse(call.Arg<string>()));
        var features = Substitute.For<IFeatureChecker>();
        features.GetLimitAsync(_tenantId, "Integrations.ApiKeys.MaxPerTenant", default).Returns(1);

        var options = new DbContextOptionsBuilder<PostgreSqlIntegrationsDbContext>()
            .UseSqlite(connection)
            .Options;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddIntegrationsModule(new ConfigurationBuilder().Build());
        services.AddScoped<IntegrationsDbContext>(_ => new PostgreSqlIntegrationsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            actor
        ));
        services.AddScoped<IModuleDbContextResolver, ModuleDbContextResolver>();
        services.AddScoped<IIdempotencyContext, IdempotencyContext>();
        services.AddSingleton(actor);
        services.AddSingleton<IDistributedLock, InMemoryDistributedLock>();
        services.AddScoped<TenantCredentialUsage>();
        services.AddSingleton(Substitute.For<IActivePersonalTokenCountReader>());
        services.AddSingleton(ids);
        services.AddSingleton(features);
        services.AddSingleton(cache);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
