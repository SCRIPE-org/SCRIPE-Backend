using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Application.Commands.Account;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using OpenIddict.Abstractions;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Relational SQLite integration tests proving <see cref="WithdrawAccountAppAuthorizationCommandHandler"/>
/// revokes OpenIddict <c>PlatformOnly</c> authorizations and linked tokens cleanly under enforced
/// <see cref="TenantWriteGuardInterceptor"/> RLS (<see cref="RlsEnforcementMode.Enforce"/>),
/// and rolls back atomically when distributed cache stamp persistence fails.
/// </summary>
public sealed class OidcGrantWithdrawalRlsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithdrawUnderEnforcedRls_RevokesAuthorizationAndTokensAtomically_ForUserAndCustomer(
        bool isOperationalUser
    )
    {
        await using var harness = await EnforcedOidcSqliteHarness.CreateAsync(isOperationalUser);
        var (authId, tokenId, foreignAuthId) = await harness.SeedGrantsAsync();

        var result = await harness.WithdrawAsync(authId);

        result.IsSuccess.Should().BeTrue();
        (await harness.GetAuthorizationStatusAsync(authId))
            .Should()
            .Be(OpenIddictConstants.Statuses.Revoked);
        (await harness.GetTokenStatusAsync(tokenId))
            .Should()
            .Be(OpenIddictConstants.Statuses.Revoked);
        (await harness.GetAuthorizationStatusAsync(foreignAuthId))
            .Should()
            .Be(OpenIddictConstants.Statuses.Valid);
        harness
            .Cache.ContainsKey(OidcGrantConstants.RevokedAuthorizationCacheKey(authId))
            .Should()
            .BeTrue();
    }

    [Fact]
    public async Task WithdrawUnderEnforcedRls_RollsBackRelationalTransaction_WhenCacheStampWriteFails()
    {
        await using var harness = await EnforcedOidcSqliteHarness.CreateAsync(
            isOperationalUser: true
        );
        var (authId, tokenId, _) = await harness.SeedGrantsAsync();
        harness.Cache.ThrowOnWrite = true;

        var result = await harness.WithdrawAsync(authId);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.ServiceUnavailable);
        (await harness.GetAuthorizationStatusAsync(authId))
            .Should()
            .Be(OpenIddictConstants.Statuses.Valid);
        (await harness.GetTokenStatusAsync(tokenId))
            .Should()
            .Be(OpenIddictConstants.Statuses.Valid);
    }

    private sealed class EnforcedOidcSqliteHarness : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly ServiceProvider _sp;
        private readonly Guid _tenantId;
        private readonly Guid _subjectId;
        private readonly Guid _foreignSubjectId;
        private readonly string _principalType;
        private readonly bool _isOperationalUser;

        public StubCacheService Cache { get; }

        private EnforcedOidcSqliteHarness(
            SqliteConnection connection,
            ServiceProvider sp,
            Guid tenantId,
            Guid subjectId,
            Guid foreignSubjectId,
            string principalType,
            bool isOperationalUser,
            StubCacheService cache
        )
        {
            _connection = connection;
            _sp = sp;
            _tenantId = tenantId;
            _subjectId = subjectId;
            _foreignSubjectId = foreignSubjectId;
            _principalType = principalType;
            _isOperationalUser = isOperationalUser;
            Cache = cache;
        }

        public static async Task<EnforcedOidcSqliteHarness> CreateAsync(bool isOperationalUser)
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();

            var tenantId = Guid.NewGuid();
            var subjectId = Guid.NewGuid();
            var foreignSubjectId = Guid.NewGuid();
            var principalType = isOperationalUser
                ? AccountPrincipalTypes.User
                : AccountPrincipalTypes.CustomerAccount;

            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.Id.Returns(subjectId);
            currentUser.IsAuthenticated.Returns(true);
            currentUser.IsOperationalUser.Returns(isOperationalUser);
            currentUser.ClaimTenantId.Returns(tenantId);
            currentUser.TenantId.Returns(tenantId);

            var cache = new StubCacheService();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IRlsElevationScope, RlsElevationScope>();
            services.AddSingleton<ICurrentUser>(currentUser);
            services.AddSingleton<RlsSessionContextAccessor>(sp => new RlsSessionContextAccessor(
                sp.GetRequiredService<ICurrentUser>(),
                sp.GetRequiredService<IRlsElevationScope>()
            ));
            services.AddSingleton(
                Microsoft.Extensions.Options.Options.Create(
                    new RowLevelSecurityOptions
                    {
                        Enabled = true,
                        EnforcementMode = RlsEnforcementMode.Enforce,
                        VerifyRuntimeRoleOnStartup = false,
                    }
                )
            );
            services.AddSingleton(sp => new TenantWriteGuardInterceptor(
                sp.GetRequiredService<RlsSessionContextAccessor>(),
                sp.GetRequiredService<IOptions<RowLevelSecurityOptions>>(),
                NullLogger<TenantWriteGuardInterceptor>.Instance
            ));
            services.AddSingleton(new DatabaseOptions { Provider = "SqlServer" });
            services.AddDbContext<SqlServerIdentityDbContext>(
                (sp, options) =>
                    options
                        .UseSqlite(connection)
                        .AddInterceptors(sp.GetRequiredService<TenantWriteGuardInterceptor>())
            );
            services.AddScoped<IdentityDbContext>(sp =>
                sp.GetRequiredService<SqlServerIdentityDbContext>()
            );
            services
                .AddOpenIddict()
                .AddCore(options =>
                    options.UseEntityFrameworkCore().UseDbContext<SqlServerIdentityDbContext>()
                );

            var sp = services.BuildServiceProvider();

            var elevation = sp.GetRequiredService<IRlsElevationScope>();
            using (elevation.Begin(RlsElevationReason.TestFixture, "OidcRlsTest.SchemaInit"))
            {
                var db = sp.GetRequiredService<SqlServerIdentityDbContext>();
                await db.Database.EnsureCreatedAsync();
                db.Tenants.Add(
                    new Tenant
                    {
                        Id = tenantId,
                        Name = "RLS Test Tenant",
                        Code = $"rls-{tenantId:N}"[..16],
                        IsActive = true,
                        IsSuspended = false,
                    }
                );
                await db.SaveChangesAsync();
            }

            return new EnforcedOidcSqliteHarness(
                connection,
                sp,
                tenantId,
                subjectId,
                foreignSubjectId,
                principalType,
                isOperationalUser,
                cache
            );
        }

        public async Task<(string AuthId, string TokenId, string ForeignAuthId)> SeedGrantsAsync()
        {
            using var scope = _sp.CreateScope();
            var elevation = scope.ServiceProvider.GetRequiredService<IRlsElevationScope>();
            using var _ = elevation.Begin(RlsElevationReason.TestFixture, "OidcRlsTest.Seed");

            var appManager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            var authManager = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
            var tokenManager = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();

            var app = await appManager.CreateAsync(
                new OpenIddictApplicationDescriptor
                {
                    ClientId = "rls-client",
                    DisplayName = "RLS Client",
                }
            );
            var appId = (await appManager.GetIdAsync(app))!;

            var ownedDesc = new OpenIddictAuthorizationDescriptor
            {
                ApplicationId = appId,
                Subject = _subjectId.ToString("D"),
                Status = OpenIddictConstants.Statuses.Valid,
                Type = OpenIddictConstants.AuthorizationTypes.Permanent,
            };
            ownedDesc.Scopes.Add(OpenIddictConstants.Scopes.OpenId);
            ownedDesc.Properties[OidcGrantConstants.AuthorizationTenantProperty] =
                JsonSerializer.SerializeToElement(_tenantId.ToString("D"));
            ownedDesc.Properties[OidcGrantConstants.AuthorizationPrincipalTypeProperty] =
                JsonSerializer.SerializeToElement(_principalType);
            var ownedAuth = await authManager.CreateAsync(ownedDesc);
            var authId = (await authManager.GetIdAsync(ownedAuth))!;

            var token = await tokenManager.CreateAsync(
                new OpenIddictTokenDescriptor
                {
                    ApplicationId = appId,
                    AuthorizationId = authId,
                    Subject = _subjectId.ToString("D"),
                    Type = OpenIddictConstants.TokenTypeHints.AccessToken,
                    Status = OpenIddictConstants.Statuses.Valid,
                    CreationDate = DateTimeOffset.UtcNow,
                    ExpirationDate = DateTimeOffset.UtcNow.AddHours(1),
                    ReferenceId = $"ref-{Guid.NewGuid():N}",
                }
            );
            var tokenId = (await tokenManager.GetIdAsync(token))!;

            var foreignDesc = new OpenIddictAuthorizationDescriptor
            {
                ApplicationId = appId,
                Subject = _foreignSubjectId.ToString("D"),
                Status = OpenIddictConstants.Statuses.Valid,
                Type = OpenIddictConstants.AuthorizationTypes.Permanent,
            };
            foreignDesc.Scopes.Add(OpenIddictConstants.Scopes.OpenId);
            foreignDesc.Properties[OidcGrantConstants.AuthorizationTenantProperty] =
                JsonSerializer.SerializeToElement(_tenantId.ToString("D"));
            foreignDesc.Properties[OidcGrantConstants.AuthorizationPrincipalTypeProperty] =
                JsonSerializer.SerializeToElement(_principalType);
            var foreignAuth = await authManager.CreateAsync(foreignDesc);
            var foreignAuthId = (await authManager.GetIdAsync(foreignAuth))!;

            return (authId, tokenId, foreignAuthId);
        }

        public async Task<Result> WithdrawAsync(string authorizationId)
        {
            using var scope = _sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var handler = new WithdrawAccountAppAuthorizationCommandHandler(
                scope.ServiceProvider.GetRequiredService<ICurrentUser>(),
                scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>(),
                scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>(),
                scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>(),
                new IdentityUnitOfWork(db),
                Cache,
                Substitute.For<IAuditService>(),
                NullLogger<WithdrawAccountAppAuthorizationCommandHandler>.Instance,
                rlsElevation: scope.ServiceProvider.GetRequiredService<IRlsElevationScope>()
            );
            return await handler.Handle(
                new WithdrawAccountAppAuthorizationCommand(authorizationId),
                CancellationToken.None
            );
        }

        public async Task<string?> GetAuthorizationStatusAsync(string authId)
        {
            using var scope = _sp.CreateScope();
            var elevation = scope.ServiceProvider.GetRequiredService<IRlsElevationScope>();
            using var _ = elevation.Begin(RlsElevationReason.TestFixture, "OidcRlsTest.ReadAuth");
            var authManager = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
            var auth = await authManager.FindByIdAsync(authId);
            return auth is null ? null : await authManager.GetStatusAsync(auth);
        }

        public async Task<string?> GetTokenStatusAsync(string tokenId)
        {
            using var scope = _sp.CreateScope();
            var elevation = scope.ServiceProvider.GetRequiredService<IRlsElevationScope>();
            using var _ = elevation.Begin(RlsElevationReason.TestFixture, "OidcRlsTest.ReadToken");
            var tokenManager = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
            var token = await tokenManager.FindByIdAsync(tokenId);
            return token is null ? null : await tokenManager.GetStatusAsync(token);
        }

        public async ValueTask DisposeAsync()
        {
            await _sp.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }

    private sealed class StubCacheService : ICacheService
    {
        private readonly Dictionary<string, object> _store = new(StringComparer.Ordinal);
        public bool ThrowOnWrite { get; set; }
        public bool ContainsKey(string key) => _store.ContainsKey(key);

        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class => Task.FromResult(_store.TryGetValue(key, out var v) ? v as T : null);

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (ThrowOnWrite)
                throw new InvalidOperationException("Simulated cache write outage.");
            _store[key] = value;
            return Task.CompletedTask;
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => Task.FromResult(_store.TryAdd(key, value));

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        ) => throw new NotSupportedException();

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            _store.Remove(key);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
        {
            foreach (var k in _store.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
                _store.Remove(k);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(_store.ContainsKey(key));

        public async Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            var existing = await GetAsync<T>(key, ct);
            if (existing is not null)
                return existing;
            var created = await factory();
            await SetAsync(key, created, expiration, ct);
            return created;
        }
    }
}
